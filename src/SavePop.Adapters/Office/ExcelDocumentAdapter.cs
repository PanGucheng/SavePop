using SavePop.Adapters.Com;
using SavePop.Adapters.Native;
using SavePop.Core.Interfaces;
using SavePop.Core.Models;
using SavePop.Core.Services;

namespace SavePop.Adapters.Office;

public sealed class ExcelDocumentAdapter : IDocumentAdapter
{
    public OfficeAppKind AppKind => OfficeAppKind.Excel;

    public bool CanHandleWindow(nint topLevelHwnd, string windowClassName)
    {
        return string.Equals(windowClassName, "XLMAIN", StringComparison.OrdinalIgnoreCase);
    }

    public DocumentQueryResult TryQueryDocument(nint topLevelHwnd)
    {
        if (!Win32WindowHelper.IsWindowAlive(topLevelHwnd))
        {
            return DocumentQueryResult.NoDocument("Excel / WPS 表格窗口已关闭");
        }

        OfficeAppKind resolvedKind = Win32WindowHelper.IsWpsProcess(topLevelHwnd)
            ? OfficeAppKind.WpsSpreadsheets
            : OfficeAppKind.Excel;

        List<nint> excel7Windows = Win32WindowHelper.FindChildWindowsByClass(topLevelHwnd, "EXCEL7");
        if (excel7Windows.Count == 0)
        {
            return DocumentQueryResult.ComBusy("未找到工作簿视图 (EXCEL7)");
        }

        bool sawBusy = false;
        string? lastError = null;

        foreach (nint excel7Hwnd in excel7Windows)
        {
            DocumentQueryResult paneResult = TryQueryExcelPane(topLevelHwnd, excel7Hwnd, resolvedKind);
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
            return DocumentQueryResult.ComBusy("Excel / WPS 表格 COM 忙");
        }

        return lastError is not null
            ? DocumentQueryResult.Error(lastError)
            : DocumentQueryResult.NoDocument("未解析到工作簿");
    }

    internal static DocumentQueryResult TryQueryExcelPane(nint topLevelHwnd, nint excel7Hwnd, OfficeAppKind appKind)
    {
        object? windowObj = null;
        object? workbookObj = null;

        try
        {
            if (!Win32WindowHelper.TryGetNativeObjectModel(excel7Hwnd, out windowObj, out int hr) || windowObj is null)
            {
                if (hr is ComHelper.RPC_E_CALL_REJECTED or ComHelper.RPC_E_SERVERCALL_RETRYLATER or ComHelper.VBA_E_IGNORE)
                {
                    return DocumentQueryResult.ComBusy("COM 忙");
                }

                return DocumentQueryResult.Error($"AccessibleObjectFromWindow(EXCEL7) HRESULT=0x{hr:X8}");
            }

            // In Excel / WPS Spreadsheets native OM on EXCEL7, Window.Parent is the Workbook
            workbookObj = ComHelper.GetProperty(windowObj, "Parent");
            if (workbookObj is null)
            {
                return DocumentQueryResult.NoDocument();
            }

            string name = ComHelper.GetStringProperty(workbookObj, "Name");
            string dirPath = ComHelper.GetStringProperty(workbookObj, "Path");
            string fullName = ComHelper.GetStringProperty(workbookObj, "FullName");
            bool isSaved = ComHelper.GetBoolProperty(workbookObj, "Saved");
            bool isReadOnly = ComHelper.GetBoolProperty(workbookObj, "ReadOnly");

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
                CapturedAtUtc: DateTimeOffset.UtcNow);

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
            ComHelper.SafeReleaseComObject(workbookObj);
            ComHelper.SafeReleaseComObject(windowObj);
        }
    }
}
