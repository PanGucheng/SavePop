using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using SavePop.Core.Services;

namespace SavePop.App.Tray;

public sealed class TrayIconController : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _enableItem;
    private readonly ToolStripMenuItem _autoStartItem;
    private readonly Dictionary<int, ToolStripMenuItem> _durationItems = [];
    private Icon? _loadedIcon;
    private bool _disposed;

    public event Action<bool>? PopupEnabledChanged;
    public event Action<int>? DisplayDurationChanged;
    public event Action<bool>? AutoStartChanged;
    public event Action? AboutRequested;
    public event Action? ExitRequested;

    public TrayIconController(AppSettings initialSettings, bool actualAutoStartState)
    {
        _menu = new ContextMenuStrip();

        _enableItem = new ToolStripMenuItem("启用保存弹窗")
        {
            CheckOnClick = true,
            Checked = initialSettings.PopupEnabled
        };
        _enableItem.Click += (_, _) =>
        {
            UpdateTooltip(_enableItem.Checked);
            PopupEnabledChanged?.Invoke(_enableItem.Checked);
        };

        var durationMenu = new ToolStripMenuItem("显示时长");
        foreach (int sec in AppSettings.AllowedDurationsSeconds)
        {
            int captured = sec;
            var item = new ToolStripMenuItem($"{sec} 秒")
            {
                Checked = initialSettings.DisplayDurationSeconds == sec
            };
            item.Click += (_, _) =>
            {
                SetDurationChecked(captured);
                DisplayDurationChanged?.Invoke(captured);
            };
            _durationItems[sec] = item;
            durationMenu.DropDownItems.Add(item);
        }

        _autoStartItem = new ToolStripMenuItem("开机自动启动")
        {
            CheckOnClick = true,
            Checked = actualAutoStartState
        };
        _autoStartItem.Click += (_, _) =>
        {
            AutoStartChanged?.Invoke(_autoStartItem.Checked);
        };

        var aboutItem = new ToolStripMenuItem("关于 SavePop");
        aboutItem.Click += (_, _) => AboutRequested?.Invoke();

        var exitItem = new ToolStripMenuItem("退出");
        exitItem.Click += (_, _) => ExitRequested?.Invoke();

        _menu.Items.Add(_enableItem);
        _menu.Items.Add(durationMenu);
        _menu.Items.Add(_autoStartItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(aboutItem);
        _menu.Items.Add(exitItem);

        _loadedIcon = LoadEmbeddedIcon();
        _notifyIcon = new NotifyIcon
        {
            Icon = _loadedIcon ?? SystemIcons.Application,
            ContextMenuStrip = _menu,
            Visible = true
        };

        UpdateTooltip(initialSettings.PopupEnabled);
    }

    public void SyncAutoStartCheck(bool isEnabled)
    {
        _autoStartItem.Checked = isEnabled;
    }

    private void SetDurationChecked(int selectedSeconds)
    {
        foreach ((int sec, ToolStripMenuItem item) in _durationItems)
        {
            item.Checked = sec == selectedSeconds;
        }
    }

    private void UpdateTooltip(bool enabled)
    {
        _notifyIcon.Text = enabled ? "SavePop - 保存后快速复制文件" : "SavePop（已暂停）";
    }

    private static Icon? LoadEmbeddedIcon()
    {
        try
        {
            using Stream? stream = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("SavePop.App.savepop.ico");
            if (stream is not null)
            {
                return new Icon(stream);
            }
        }
        catch
        {
            // Fallback to default system icon
        }

        return null;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        try
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
        }
        catch
        {
            // Ignore cleanup errors
        }

        _menu.Dispose();
        _loadedIcon?.Dispose();
    }
}
