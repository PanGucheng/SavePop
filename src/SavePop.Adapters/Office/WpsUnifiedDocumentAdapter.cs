using SavePop.Adapters.Native;
using SavePop.Core.Interfaces;
using SavePop.Core.Models;

namespace SavePop.Adapters.Office;

/// <summary>
/// Handles WPS Office All-in-One unified container windows (Prometheus) that host
/// mixed Writer (_WwG), Spreadsheets (EXCEL7), and Presentation (mdiClass/paneClassDC)
/// tabs inside a single top-level window by inspecting visible child panes in Z-order.
/// </summary>
public sealed class WpsUnifiedDocumentAdapter : IDocumentAdapter
{
    private static readonly HashSet<string> DocumentPaneClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "_WwG",
        "EXCEL7",
        "mdiClass",
        "paneClassDC"
    };

    public OfficeAppKind AppKind => OfficeAppKind.WpsWriter;

    public bool CanHandleWindow(nint topLevelHwnd, string windowClassName)
    {
        return string.Equals(windowClassName, "Prometheus", StringComparison.OrdinalIgnoreCase);
    }

    public DocumentQueryResult TryQueryDocument(nint topLevelHwnd)
    {
        if (!Win32WindowHelper.IsWindowAlive(topLevelHwnd))
        {
            return DocumentQueryResult.NoDocument("WPS 窗口已关闭");
        }

        List<(nint Hwnd, string ClassName)> panes =
            Win32WindowHelper.FindChildWindowsByClasses(topLevelHwnd, DocumentPaneClasses);

        if (panes.Count == 0)
        {
            return DocumentQueryResult.NoDocument("当前 WPS 标签页不是受支持的文档类型");
        }

        bool sawBusy = false;
        string? lastError = null;

        foreach ((nint paneHwnd, string cls) in panes)
        {
            DocumentQueryResult res = cls.ToUpperInvariant() switch
            {
                "_WWG" => WordDocumentAdapter.TryQueryWordPane(topLevelHwnd, paneHwnd, OfficeAppKind.WpsWriter),
                "EXCEL7" => ExcelDocumentAdapter.TryQueryExcelPane(topLevelHwnd, paneHwnd, OfficeAppKind.WpsSpreadsheets),
                _ => PowerPointDocumentAdapter.TryQueryPresentationPane(topLevelHwnd, paneHwnd, OfficeAppKind.WpsPresentation)
            };

            if (res.Status == DocumentQueryStatus.Ok)
            {
                return res;
            }

            if (res.Status == DocumentQueryStatus.ComBusy)
            {
                sawBusy = true;
            }
            else if (res.ErrorMessage is not null)
            {
                lastError = res.ErrorMessage;
            }
        }

        if (sawBusy)
        {
            return DocumentQueryResult.ComBusy("WPS COM 忙");
        }

        return lastError is not null
            ? DocumentQueryResult.Error(lastError)
            : DocumentQueryResult.NoDocument("未解析到 WPS 文档");
    }
}
