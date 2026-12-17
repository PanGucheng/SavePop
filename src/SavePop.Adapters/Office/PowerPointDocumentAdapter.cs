using SavePop.Adapters.Com;
using SavePop.Adapters.Native;
using SavePop.Core.Interfaces;
using SavePop.Core.Models;
using SavePop.Core.Services;

namespace SavePop.Adapters.Office;

public sealed class PowerPointDocumentAdapter : IDocumentAdapter
{
    public OfficeAppKind AppKind => OfficeAppKind.PowerPoint;

    public bool CanHandleWindow(nint topLevelHwnd, string windowClassName)
    {
        return string.Equals(windowClassName, "PPTFrameClass", StringComparison.OrdinalIgnoreCase);
    }

    public DocumentQueryResult TryQueryDocument(nint topLevelHwnd)
    {
        if (!Win32WindowHelper.IsWindowAlive(topLevelHwnd))
        {
            return DocumentQueryResult.NoDocument("PowerPoint 窗口已关闭");
        }

        // PowerPoint 2013+/2021 exposes DocumentWindow OBJID_NATIVEOM on mdiClass;
        // older versions used paneClassDC. Check both (visible first).
        List<nint> candidateWindows = Win32WindowHelper.FindChildWindowsByClass(topLevelHwnd, "mdiClass");
        candidateWindows.AddRange(Win32WindowHelper.FindChildWindowsByClass(topLevelHwnd, "paneClassDC"));
        if (candidateWindows.Count == 0)
        {
            return DocumentQueryResult.ComBusy("未找到 PowerPoint 演示视图 (mdiClass / paneClassDC)");
        }

        bool sawBusy = false;
        string? lastError = null;

        foreach (nint paneHwnd in candidateWindows)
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
                        sawBusy = true;
                    }
                    else
                    {
                        lastError = $"AccessibleObjectFromWindow(paneClassDC) HRESULT=0x{hr:X8}";
                    }

                    continue;
                }

                presObj = TryGetPresentation(nativeObj, out parentObj);
                if (presObj is null)
                {
                    continue;
                }

                string name = ComHelper.GetStringProperty(presObj, "Name");
                string dirPath = ComHelper.GetStringProperty(presObj, "Path");
                string fullName = ComHelper.GetStringProperty(presObj, "FullName");
                bool isSaved = ComHelper.GetBoolProperty(presObj, "Saved");
                bool isReadOnly = ComHelper.GetBoolProperty(presObj, "ReadOnly");

                bool isLocal = LocalPathValidator.IsValidLocalFilePath(fullName, dirPath);
                string normalizedFullName = isLocal ? (LocalPathValidator.TryNormalizePath(fullName) ?? fullName) : fullName;
                string identity = WordDocumentAdapter.BuildDocumentIdentity(
                    OfficeAppKind.PowerPoint,
                    topLevelHwnd,
                    isLocal,
                    normalizedFullName,
                    name);

                var snapshot = new DocumentSnapshot(
                    AppKind: OfficeAppKind.PowerPoint,
                    TopLevelWindowHandle: topLevelHwnd,
                    DocumentIdentity: identity,
                    Name: name,
                    DirectoryPath: dirPath,
                    FullName: normalizedFullName,
                    IsSaved: isSaved,
                    IsBackgroundSaving: false,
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
                ComHelper.SafeReleaseComObject(presObj);
                ComHelper.SafeReleaseComObject(parentObj);
                ComHelper.SafeReleaseComObject(nativeObj);
            }
        }

        if (sawBusy)
        {
            return DocumentQueryResult.ComBusy("PowerPoint COM 忙");
        }

        return lastError is not null
            ? DocumentQueryResult.Error(lastError)
            : DocumentQueryResult.NoDocument("未解析到 PowerPoint 演示文稿");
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
            // Fall through to try Parent.Presentation (e.g., Pane -> DocumentWindow -> Presentation)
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
