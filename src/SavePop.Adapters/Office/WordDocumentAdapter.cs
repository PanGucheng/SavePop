using SavePop.Adapters.Com;
using SavePop.Adapters.Native;
using SavePop.Core.Interfaces;
using SavePop.Core.Models;
using SavePop.Core.Services;

namespace SavePop.Adapters.Office;

public sealed class WordDocumentAdapter : IDocumentAdapter
{
    public OfficeAppKind AppKind => OfficeAppKind.Word;

    public bool CanHandleWindow(nint topLevelHwnd, string windowClassName)
    {
        return string.Equals(windowClassName, "OpusApp", StringComparison.OrdinalIgnoreCase);
    }

    public DocumentQueryResult TryQueryDocument(nint topLevelHwnd)
    {
        if (!Win32WindowHelper.IsWindowAlive(topLevelHwnd))
        {
            return DocumentQueryResult.NoDocument("Word / WPS 文字窗口已关闭");
        }

        OfficeAppKind resolvedKind = Win32WindowHelper.IsWpsProcess(topLevelHwnd)
            ? OfficeAppKind.WpsWriter
            : OfficeAppKind.Word;

        List<nint> wwgWindows = Win32WindowHelper.FindChildWindowsByClass(topLevelHwnd, "_WwG");
        if (wwgWindows.Count == 0)
        {
            return DocumentQueryResult.ComBusy("未找到文档视图 (_WwG)");
        }

        bool sawBusy = false;
        string? lastError = null;

        foreach (nint wwgHwnd in wwgWindows)
        {
            DocumentQueryResult paneResult = TryQueryWordPane(topLevelHwnd, wwgHwnd, resolvedKind);
            if (paneResult.Status == DocumentQueryStatus.Ok)
            {
                return paneResult;
            }

            if (paneResult.Status == DocumentQueryStatus.ComBusy)
            {
                sawBusy = true;
            }
            else if (paneResult.ErrorMessage is not null)
            {
                lastError = paneResult.ErrorMessage;
            }
        }

        if (sawBusy)
        {
            return DocumentQueryResult.ComBusy("Word / WPS 文字 COM 忙");
        }

        return lastError is not null
            ? DocumentQueryResult.Error(lastError)
            : DocumentQueryResult.NoDocument("未解析到文档");
    }

    internal static DocumentQueryResult TryQueryWordPane(nint topLevelHwnd, nint wwgHwnd, OfficeAppKind appKind)
    {
        object? windowObj = null;
        object? docObj = null;
        object? appObj = null;

        try
        {
            if (!Win32WindowHelper.TryGetNativeObjectModel(wwgHwnd, out windowObj, out int hr) || windowObj is null)
            {
                if (hr is ComHelper.RPC_E_CALL_REJECTED or ComHelper.RPC_E_SERVERCALL_RETRYLATER or ComHelper.VBA_E_IGNORE)
                {
                    return DocumentQueryResult.ComBusy("COM 忙");
                }

                return DocumentQueryResult.Error($"AccessibleObjectFromWindow(_WwG) HRESULT=0x{hr:X8}");
            }

            docObj = ComHelper.GetProperty(windowObj, "Document");
            if (docObj is null)
            {
                return DocumentQueryResult.NoDocument();
            }

            appObj = ComHelper.GetProperty(windowObj, "Application");

            string name = ComHelper.GetStringProperty(docObj, "Name");
            string dirPath = ComHelper.GetStringProperty(docObj, "Path");
            string fullName = ComHelper.GetStringProperty(docObj, "FullName");
            bool isSaved = ComHelper.GetBoolProperty(docObj, "Saved");
            bool isReadOnly = ComHelper.GetBoolProperty(docObj, "ReadOnly");

            int bgSavingStatus = 0;
            bool hasActiveSelection = false;
            if (appObj is not null)
            {
                try
                {
                    bgSavingStatus = ComHelper.GetInt32Property(appObj, "BackgroundSavingStatus");
                }
                catch
                {
                    bgSavingStatus = 0;
                }

                hasActiveSelection = TryReadWordHasActiveSelection(appObj);
            }

            bool isLocal = LocalPathValidator.IsValidLocalFilePath(fullName, dirPath);
            string normalizedFullName = isLocal ? (LocalPathValidator.TryNormalizePath(fullName) ?? fullName) : fullName;
            string identity = BuildDocumentIdentity(appKind, topLevelHwnd, isLocal, normalizedFullName, name);

            var snapshot = new DocumentSnapshot(
                AppKind: appKind,
                TopLevelWindowHandle: topLevelHwnd,
                DocumentIdentity: identity,
                Name: name,
                DirectoryPath: dirPath,
                FullName: normalizedFullName,
                IsSaved: isSaved,
                IsBackgroundSaving: bgSavingStatus > 0,
                IsLocalFile: isLocal,
                IsReadOnly: isReadOnly,
                CapturedAtUtc: DateTimeOffset.UtcNow,
                HasActiveSelection: hasActiveSelection);

            return DocumentQueryResult.Ok(snapshot);
        }
        catch (Exception ex) when (ComHelper.IsComBusy(ex))
        {
            return DocumentQueryResult.ComBusy("COM 忙");
        }
        catch (Exception ex)
        {
            return DocumentQueryResult.Error(ex.Message);
        }
        finally
        {
            ComHelper.SafeReleaseComObject(appObj);
            ComHelper.SafeReleaseComObject(docObj);
            ComHelper.SafeReleaseComObject(windowObj);
        }
    }

    private static bool TryReadWordHasActiveSelection(object appObj)
    {
        object? selObj = null;
        try
        {
            selObj = ComHelper.GetProperty(appObj, "Selection");
            if (selObj is null)
            {
                return false;
            }

            // wdNoSelection = 0, wdSelectionIP = 1 (blinking caret only, nothing selected)
            int selType = ComHelper.GetInt32Property(selObj, "Type", 1);
            return selType is not (0 or 1);
        }
        catch
        {
            return false;
        }
        finally
        {
            ComHelper.SafeReleaseComObject(selObj);
        }
    }

    internal static string BuildDocumentIdentity(
        OfficeAppKind appKind,
        nint topLevelHwnd,
        bool isLocal,
        string normalizedFullName,
        string name)
    {
        if (isLocal && !string.IsNullOrWhiteSpace(normalizedFullName))
        {
            return $"{appKind}|hwnd:0x{topLevelHwnd:X}|path:{normalizedFullName.ToUpperInvariant()}";
        }

        return $"{appKind}|hwnd:0x{topLevelHwnd:X}|unsaved:{name.ToUpperInvariant()}";
    }
}
