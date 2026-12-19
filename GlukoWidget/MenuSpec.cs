using System.Windows.Controls;
using WF = System.Windows.Forms;

namespace GlukoWidget;

/// <summary>Popis položky menu – stejné menu se vytvoří pro widget, panel na liště (WPF) i ikonu u hodin (WinForms).</summary>
public record MenuSpec(string Header, Action? Click = null, bool? Checked = null, bool Enabled = true, List<MenuSpec>? Children = null)
{
    public static MenuSpec Separator => new("-");
    public bool IsSeparator => Header == "-";

    public static void Fill(ContextMenu menu, IEnumerable<MenuSpec> items)
    {
        menu.Items.Clear();
        foreach (var it in items) menu.Items.Add(ToWpf(it));
    }

    private static object ToWpf(MenuSpec s)
    {
        if (s.IsSeparator) return new Separator();
        var mi = new MenuItem
        {
            Header = s.Header,
            IsEnabled = s.Enabled,
            IsCheckable = false,
            IsChecked = s.Checked == true,
        };
        if (s.Children != null)
            foreach (var c in s.Children) mi.Items.Add(ToWpf(c));
        else if (s.Click != null)
            mi.Click += (_, _) => s.Click();
        return mi;
    }

    public static void Fill(WF.ContextMenuStrip menu, IEnumerable<MenuSpec> items)
    {
        menu.Items.Clear();
        foreach (var it in items) menu.Items.Add(ToForms(it));
    }

    private static WF.ToolStripItem ToForms(MenuSpec s)
    {
        if (s.IsSeparator) return new WF.ToolStripSeparator();
        var mi = new WF.ToolStripMenuItem(s.Header) { Enabled = s.Enabled, Checked = s.Checked == true };
        if (s.Children != null)
            foreach (var c in s.Children) mi.DropDownItems.Add(ToForms(c));
        else if (s.Click != null)
            mi.Click += (_, _) => s.Click();
        return mi;
    }
}

/// <summary>Co se má aktuálně zobrazit (sdílí widget, panel na liště i ikona).</summary>
public record DisplayState(
    bool HasValue,
    string Value,
    string Arrow,
    System.Windows.Media.Color Color,
    bool Stale,
    bool Urgent,
    string Ago,
    string Unit,
    string Name,
    string? Error,
    string LastTime,
    string Id = "",
    string Short = "",
    string AgoShort = "");
