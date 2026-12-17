using SavePop.Adapters.Com;
using SavePop.Adapters.Native;
using SavePop.Core.Interfaces;
using SavePop.Core.Models;
using SavePop.Core.Services;

namespace SavePop.Adapters.Office;

public sealed class PowerPointDocumentAdapter : IDocumentAdapter
{
    private static readonly HashSet<string> SupportedTopClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "PPTFrameClass",
        "PP12FrameClass",
        "PP11FrameClass",
        "PP10FrameClass"
    };

    public OfficeAppKind AppKind => OfficeAppKind.PowerPoint;

    public bool CanHandleWindow(nint topLevelHwnd, string windowClassName)
    {
        return SupportedTopClasses.Contains(windowClassName);
    }

    public DocumentQueryResult TryQueryDocument(nint topLevelHwnd)
    {
        if (!Win32WindowHelper.IsWindowAlive(topLevelHwnd))
        {
            return DocumentQueryResult.NoDocument("PowerPoint / WPS 演示窗口已关闭");
        }

        string topClass = Win32WindowHelper.GetWindowClassName(topLevelHwnd);
        bool isWps = !string.Equals(topClass, "PPTFrameClass", StringComparison.OrdinalIgnoreCase) ||
                     Win32WindowHelper.IsWpsProcess(topLevelHwnd);
        OfficeAppKind resolvedKind = isWps ? OfficeAppKind.WpsPresentation : OfficeAppKind.PowerPoint;

        // PowerPoint 2013+/2021 and WPS Presentation expose DocumentWindow OBJID_NATIVEOM on mdiClass;
        // older versions used paneClassDC. Check both (visible first, preserving Z-order).
        List<nint> candidateWindows = Win32WindowHelper.FindChildWindowsByClass(topLevelHwnd, "mdiClass");
        candidateWindows.AddRange(Win32WindowHelper.FindChildWindowsByClass(topLevelHwnd, "paneClassDC"));
        if (candidateWindows.Count == 0)
        {
            return DocumentQueryResult.ComBusy("未找到演示视图 (mdiClass / paneClassDC)");
        }

        bool sawBusy = false;
        string? lastError = null;

        foreach (nint paneHwnd in candidateWindows)
        {
            DocumentQueryResult paneResult = TryQueryPresentationPane(topLevelHwnd, paneHwnd, resolvedKind);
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
            return DocumentQueryResult.ComBusy("PowerPoint / WPS 演示 COM 忙");
        }

        return lastError is not null
            ? DocumentQueryResult.Error(lastError)
            : DocumentQueryResult.NoDocument("未解析到演示文稿");
    }

    internal static DocumentQueryResult TryQueryPresentationPane(nint topLevelHwnd, nint paneHwnd, OfficeAppKind appKind)
    {
        object? nativeObj = null;
        object? parentObj = null;
        object? presObj = null;

        try
        {
            if (!Win32WindowHelper.TryGetNativeObjectModel(paneHwnd, out nativeObj, out int hr) || nativeObj is null)
            {
                if (hr is ComHelper.RPC_E_CALL_REJECTED or ComHelper.RPC_E_SERVERCALL_RETRYLATER or ComHelper.VBA_E_IGNORE)
                {
                    return DocumentQueryResult.ComBusy("COM 忙");
                }

                return DocumentQueryResult.Error($"AccessibleObjectFromWindow(mdiClass/paneClassDC) HRESULT=0x{hr:X8}");
            }

            presObj = TryGetPresentation(nativeObj, out parentObj);
            if (presObj is null)
            {
                return DocumentQueryResult.NoDocument();
            }

            string name = ComHelper.GetStringProperty(presObj, "Name");
            string dirPath = ComHelper.GetStringProperty(presObj, "Path");
            string fullName = ComHelper.GetStringProperty(presObj, "FullName");
            bool isSaved = ComHelper.GetBoolProperty(presObj, "Saved");
            bool isReadOnly = ComHelper.GetBoolProperty(presObj, "ReadOnly");

            bool hasActiveSelection = TryReadPresentationHasActiveSelection(parentObj ?? nativeObj);

            bool isLocal = LocalPathValidator.IsValidLocalFilePath(fullName, dirPath);
            string normalizedFullName = isLocal ? (LocalPathValidator.TryNormalizePath(fullName) ?? fullName) : fullName;
            string identity = WordDocumentAdapter.BuildDocumentIdentity(
                appKind,
                topLevelHwnd,
                isLocal,
                normalizedFullName,
                name);

            var snapshot = new DocumentSnapshot(
                AppKind: appKind,
                TopLevelWindowHandle: topLevelHwnd,
                DocumentIdentity: identity,
                Name: name,
                DirectoryPath: dirPath,
                FullName: normalizedFullName,
                IsSaved: isSaved,
                IsBackgroundSaving: false,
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
            ComHelper.SafeReleaseComObject(presObj);
            ComHelper.SafeReleaseComObject(parentObj);
            ComHelper.SafeReleaseComObject(nativeObj);
        }
    }

    private static bool TryReadPresentationHasActiveSelection(object docWindowObj)
    {
        object? selObj = null;
        object? textRangeObj = null;
        try
        {
            selObj = ComHelper.GetProperty(docWindowObj, "Selection");
            if (selObj is null)
            {
                return false;
            }

            // ppSelectionNone = 0, ppSelectionSlides = 1, ppSelectionShapes = 2, ppSelectionText = 3
            int selType = ComHelper.GetInt32Property(selObj, "Type", 0);
            if (selType == 0)
            {
                return false;
            }

            if (selType == 3)
            {
                textRangeObj = ComHelper.GetProperty(selObj, "TextRange");
                if (textRangeObj is not null)
                {
                    int len = ComHelper.GetInt32Property(textRangeObj, "Length", 0);
                    return len > 0;
                }

                return false;
            }

            return true;
        }
        catch
        {
            return false;
        }
        finally
        {
            ComHelper.SafeReleaseComObject(textRangeObj);
            ComHelper.SafeReleaseComObject(selObj);
        }
    }

    private static object? TryGetPresentation(object nativeObj, out object? parentObj)
    {
        parentObj = null;

        try
        {
            object? direct = ComHelper.GetProperty(nativeObj, "Presentation");
            if (direct is not null)
            {
                return direct;
            }
        }
        catch (Exception ex) when (!ComHelper.IsComBusy(ex))
        {
            // Fall through to try Parent.Presentation
        }

        parentObj = ComHelper.GetProperty(nativeObj, "Parent");
        if (parentObj is not null)
        {
            try
            {
                return ComHelper.GetProperty(parentObj, "Presentation");
            }
            catch (Exception ex) when (!ComHelper.IsComBusy(ex))
            {
                return null;
            }
        }

        return null;
    }
}
