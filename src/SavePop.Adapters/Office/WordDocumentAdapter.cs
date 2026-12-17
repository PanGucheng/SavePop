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
            return DocumentQueryResult.NoDocument("Word 窗口已关闭");
        }

        List<nint> wwgWindows = Win32WindowHelper.FindChildWindowsByClass(topLevelHwnd, "_WwG");
        if (wwgWindows.Count == 0)
        {
            // May happen transiently when Backstage / modal view hides document pane
            return DocumentQueryResult.ComBusy("未找到 Word 文档视图 (_WwG)");
        }

        bool sawBusy = false;
        string? lastError = null;

        foreach (nint wwgHwnd in wwgWindows)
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
                        sawBusy = true;
                    }
                    else
                    {
                        lastError = $"AccessibleObjectFromWindow(_WwG) HRESULT=0x{hr:X8}";
                    }

                    continue;
                }

                docObj = ComHelper.GetProperty(windowObj, "Document");
                if (docObj is null)
                {
                    continue;
                }

                appObj = ComHelper.GetProperty(windowObj, "Application");

                string name = ComHelper.GetStringProperty(docObj, "Name");
                string dirPath = ComHelper.GetStringProperty(docObj, "Path");
                string fullName = ComHelper.GetStringProperty(docObj, "FullName");
                bool isSaved = ComHelper.GetBoolProperty(docObj, "Saved");
                bool isReadOnly = ComHelper.GetBoolProperty(docObj, "ReadOnly");

                int bgSavingStatus = 0;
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
                }

                bool isLocal = LocalPathValidator.IsValidLocalFilePath(fullName, dirPath);
                string normalizedFullName = isLocal ? (LocalPathValidator.TryNormalizePath(fullName) ?? fullName) : fullName;
                string identity = BuildDocumentIdentity(OfficeAppKind.Word, topLevelHwnd, isLocal, normalizedFullName, name);

                var snapshot = new DocumentSnapshot(
                    AppKind: OfficeAppKind.Word,
                    TopLevelWindowHandle: topLevelHwnd,
                    DocumentIdentity: identity,
                    Name: name,
                    DirectoryPath: dirPath,
                    FullName: normalizedFullName,
                    IsSaved: isSaved,
                    IsBackgroundSaving: bgSavingStatus > 0,
                    IsLocalFile: isLocal,
                    IsReadOnly: isReadOnly,
                    CapturedAtUtc: DateTimeOffset.UtcNow);

                return DocumentQueryResult.Ok(snapshot);
            }
            catch (Exception ex) when (ComHelper.IsComBusy(ex))
            {
                sawBusy = true;
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
            }
            finally
            {
                ComHelper.SafeReleaseComObject(appObj);
                ComHelper.SafeReleaseComObject(docObj);
                ComHelper.SafeReleaseComObject(windowObj);
            }
        }

        if (sawBusy)
        {
            return DocumentQueryResult.ComBusy("Word COM 忙");
        }

        return lastError is not null
            ? DocumentQueryResult.Error(lastError)
            : DocumentQueryResult.NoDocument("未解析到 Word 文档");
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
