// Stackshot - Historial: pick several captures and move them to the Recycle Bin.
// MIT License - https://github.com/rubenitx/stackshot
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Stackshot
{
    public partial class HomeWindow
    {
        bool historySelecting;
        readonly HashSet<string> historyPicked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        StackPanel historyActions;

        FrameworkElement HistoryActionChips()
        {
            historySelecting = false;
            historyPicked.Clear();
            historyActions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0) };
            HistoryPaintActions();
            return historyActions;
        }

        void HistoryPaintActions()
        {
            if (historyActions == null) return;
            historyActions.Children.Clear();
            if (!historySelecting)
            {
                HistoryAction(I18n.T("Seleccionar", "Select"), false, delegate { HistorySelect(true); });
                return;
            }
            HistoryAction(I18n.T("Seleccionar todo", "Select all"), false, HistoryPickAll);
            int n = historyPicked.Count;
            if (n > 0) HistoryAction(I18n.T("Borrar", "Delete") + " (" + n + ")", true, HistoryDeletePicked);
            HistoryAction(I18n.Cancel, false, delegate { HistorySelect(false); });
        }

        // The same pill as the filter chips; red for the one that deletes.
        void HistoryAction(string text, bool danger, Action act)
        {
            Palette pal = Ds.Brushes;
            Border c = new TapBorder { CornerRadius = new CornerRadius(13), Height = 26, Padding = new Thickness(12, 0, 12, 1), Margin = new Thickness(0, 0, 6, 0), Cursor = Cursors.Hand,
                                       BorderBrush = Ds.Brush(pal.Hairline), BorderThickness = HcPaint.Edge, Label = text, Do = act };
            c.Child = Label(text, Ds.Medium, 12.5, danger ? pal.OnAccent : pal.Label);
            c.Background = Ds.Brush(danger ? pal.Red : pal.Control);
            if (!danger)
            {
                c.MouseEnter += delegate { c.Background = Ds.Brush(pal.ControlHover); };
                c.MouseLeave += delegate { c.Background = Ds.Brush(pal.Control); };
            }
            c.MouseLeftButtonUp += delegate { act(); };
            historyActions.Children.Add(c);
        }

        // Builds the grid again so every thumbnail shows its current state.
        void HistoryRepaintGrid()
        {
            HistoryPaintActions();
            if (historyGrid != null && historyShown != null) historyGrid.Set(historyShown, historyWords);
        }

        void HistorySelect(bool on)
        {
            historySelecting = on;
            historyPicked.Clear();
            HistoryRepaintGrid();
        }

        // All that the current search and filter show, including rows scrolled out of view.
        void HistoryPickAll()
        {
            if (historyShown == null) return;
            foreach (HistoryItem it in historyShown) historyPicked.Add(it.Path);
            HistoryRepaintGrid();
        }

        // What a search or filter hides is no longer picked: nothing unseen gets deleted.
        void HistoryKeepShown(List<HistoryItem> shown)
        {
            if (historyPicked.Count == 0) return;
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (HistoryItem it in shown) seen.Add(it.Path);
            historyPicked.IntersectWith(seen);
            HistoryPaintActions();
        }

        bool HistoryToggle(HistoryItem it)
        {
            bool on = !historyPicked.Remove(it.Path);
            if (on) historyPicked.Add(it.Path);
            HistoryPaintActions();
            return on;
        }

        void HistoryDeletePicked()
        {
            int n = historyPicked.Count;
            if (n == 0) return;
            string title = I18n.T("\u00BFBorrar la selecci\u00F3n?", "Delete selection?") + " (" + n + ")";
            string text = I18n.T("Los archivos van a la Papelera de reciclaje.", "The files are moved to the Recycle Bin.");
            if (DocAlert.Ask(this, title, text, new string[] { I18n.T("Borrar", "Delete"), I18n.Cancel }, 0, 1) != 0) return;
            List<string> paths = new List<string>();
            foreach (string p in historyPicked) if (File.Exists(p)) paths.Add(Path.GetFullPath(p));
            if (paths.Count > 0 && !Recycle(paths))
                owner.Notify(I18n.T("No se pudo borrar todo", "Could not delete everything"), I18n.T("Algunos archivos siguen en su carpeta.", "Some files are still in their folder."));
            HistorySelect(false);
            HistoryLoad(false);
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct FileOp
        {
            public IntPtr Window;
            public uint Func;
            public IntPtr From;
            public IntPtr To;
            public ushort Flags;
            [MarshalAs(UnmanagedType.Bool)] public bool Aborted;
            public IntPtr Mappings;
            public IntPtr Title;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHFileOperationW(ref FileOp op);

        // FO_DELETE with undo. Windows warns first if a file can't go to the Recycle Bin (network drives).
        // This struct layout is for 64-bit Windows.
        static bool Recycle(List<string> paths)
        {
            FileOp op = new FileOp();
            op.Func = 3;                          // FO_DELETE
            op.Flags = 0x0040 | 0x0010 | 0x4000;  // ALLOWUNDO, NOCONFIRMATION, WANTNUKEWARNING
            op.From = Marshal.StringToHGlobalUni(string.Join("\0", paths.ToArray()) + "\0\0");
            try { return SHFileOperationW(ref op) == 0 && !op.Aborted; }
            finally { Marshal.FreeHGlobal(op.From); }
        }
    }
}
