using System.IO;
using System.Windows.Automation;
using SavePop.Adapters.Native;
using SavePop.Core.Interfaces;
using SavePop.Core.Models;
using SavePop.Core.Services;

namespace SavePop.Adapters.Office;

/// <summary>
/// Supports local PDF files opened in Microsoft Edge by reading the active tab's
/// Omnibox (ClassName=OmniboxViewViews) via Windows UI Automation.
/// Caches the Omnibox AutomationElement per Edge HWND on the STA worker thread
/// so repeat queries complete in ~1-2ms instead of walking the UIA tree.
/// </summary>
public sealed class EdgePdfDocumentAdapter : IDocumentAdapter
{
    private static readonly PropertyCondition OmniboxCondition =
        new(AutomationElement.ClassNameProperty, "OmniboxViewViews");

    // Accessed exclusively on the single STA COM worker thread
    private readonly Dictionary<nint, AutomationElement> _omniboxCache = [];

    public OfficeAppKind AppKind => OfficeAppKind.EdgePdf;

    public bool CanHandleWindow(nint topLevelHwnd, string windowClassName)
    {
        if (!string.Equals(windowClassName, "Chrome_WidgetWin_1", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string procName = Win32WindowHelper.GetWindowProcessName(topLevelHwnd);
        return string.Equals(procName, "msedge", StringComparison.OrdinalIgnoreCase);
    }

    public DocumentQueryResult TryQueryDocument(nint topLevelHwnd)
    {
        if (!Win32WindowHelper.IsWindowAlive(topLevelHwnd))
        {
            _omniboxCache.Remove(topLevelHwnd);
            return DocumentQueryResult.NoDocument("Edge 窗口已关闭");
        }

        try
        {
            if (!TryReadOmnibox(topLevelHwnd, out string? rawValue, out bool hasFocus))
            {
                return DocumentQueryResult.NoDocument("未找到 Edge 地址栏");
            }

            // Do not trigger while the user is actively typing/editing inside the address bar
            if (hasFocus)
            {
                return DocumentQueryResult.NoDocument("地址栏处于编辑状态");
            }

            string? localPdfPath = EdgePdfPathParser.TryParseLocalPdfPath(rawValue);
            if (localPdfPath is null || string.IsNullOrWhiteSpace(localPdfPath))
            {
                // Not a local PDF tab (e.g. https:// web page or edge:// page)
                return DocumentQueryResult.Unsupported();
            }

            if (!File.Exists(localPdfPath))
            {
                return DocumentQueryResult.NoDocument("本地 PDF 文件不存在");
            }

            string dir = Path.GetDirectoryName(localPdfPath) ?? string.Empty;
            string fileName = Path.GetFileName(localPdfPath);
            string identity = WordDocumentAdapter.BuildDocumentIdentity(
                OfficeAppKind.EdgePdf,
                topLevelHwnd,
                isLocal: true,
                localPdfPath,
                fileName);

            var snapshot = new DocumentSnapshot(
                AppKind: OfficeAppKind.EdgePdf,
                TopLevelWindowHandle: topLevelHwnd,
                DocumentIdentity: identity,
                Name: fileName,
                DirectoryPath: dir,
                FullName: localPdfPath,
                IsSaved: true,
                IsBackgroundSaving: false,
                IsLocalFile: true,
                IsReadOnly: false,
                CapturedAtUtc: DateTimeOffset.UtcNow);

            return DocumentQueryResult.Ok(snapshot);
        }
        catch (ElementNotAvailableException)
        {
            _omniboxCache.Remove(topLevelHwnd);
            return DocumentQueryResult.ComBusy("Edge UIA 忙");
        }
        catch (Exception ex)
        {
            return DocumentQueryResult.Error(ex.Message);
        }
    }

    private bool TryReadOmnibox(nint topLevelHwnd, out string? value, out bool hasKeyboardFocus)
    {
        value = null;
        hasKeyboardFocus = false;

        // Fast path: reuse cached Omnibox element (~1-2ms)
        if (_omniboxCache.TryGetValue(topLevelHwnd, out AutomationElement? cached))
        {
            try
            {
                if (TryExtractFromElement(cached, out value, out hasKeyboardFocus))
                {
                    return true;
                }
            }
            catch (ElementNotAvailableException)
            {
                // Stale element; fall through to re-acquire
            }
            catch
            {
                // Fall through to re-acquire
            }

            _omniboxCache.Remove(topLevelHwnd);
        }

        AutomationElement? root = AutomationElement.FromHandle(topLevelHwnd);
        if (root is null)
        {
            return false;
        }

        AutomationElement? omnibox = root.FindFirst(TreeScope.Descendants, OmniboxCondition);
        if (omnibox is null)
        {
            return false;
        }

        if (_omniboxCache.Count > 16)
        {
            _omniboxCache.Clear();
        }

        _omniboxCache[topLevelHwnd] = omnibox;
        return TryExtractFromElement(omnibox, out value, out hasKeyboardFocus);
    }

    private static bool TryExtractFromElement(AutomationElement omnibox, out string? value, out bool hasKeyboardFocus)
    {
        value = null;
        hasKeyboardFocus = omnibox.Current.HasKeyboardFocus;

        if (!omnibox.TryGetCurrentPattern(ValuePattern.Pattern, out object? patternObj) ||
            patternObj is not ValuePattern valuePattern)
        {
            return false;
        }

        value = valuePattern.Current.Value;
        return true;
    }
}
