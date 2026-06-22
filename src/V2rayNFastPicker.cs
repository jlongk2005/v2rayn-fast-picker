using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;

namespace V2rayNFastPicker
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new PickerForm());
        }
    }

    internal sealed class PickerForm : Form
    {
        private const int VisibleDockStrip = 7;
        private const int SnapDistance = 34;
        private readonly Button speedButton;
        private readonly Button closeButton;
        private readonly Label titleLabel;
        private readonly Label statusLabel;
        private readonly Button[] nodeButtons;
        private readonly System.Windows.Forms.Timer dockTimer;
        private readonly V2rayNController controller;
        private List<NodeResult> latestResults = new List<NodeResult>();
        private Point dragStart;
        private DockEdge dockEdge = DockEdge.None;
        private Rectangle expandedBounds;
        private bool edgeHidden;

        public PickerForm()
        {
            controller = new V2rayNController(SetStatus);
            Text = "v2rayN";
            Icon = LoadAppIcon();
            StartPosition = FormStartPosition.Manual;
            Size = new Size(294, 190);
            MinimumSize = Size;
            MaximumSize = Size;
            TopMost = true;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = true;
            BackColor = Color.FromArgb(246, 247, 249);
            Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Regular, GraphicsUnit.Point);
            DoubleBuffered = true;
            Location = new Point(Screen.PrimaryScreen.WorkingArea.Right - Width - 22, Screen.PrimaryScreen.WorkingArea.Top + 118);

            closeButton = new Button
            {
                Text = "",
                Location = new Point(10, 7),
                Size = new Size(22, 22),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.Transparent,
                BackgroundImage = Icon.ToBitmap(),
                BackgroundImageLayout = ImageLayout.Zoom,
                Cursor = Cursors.Hand,
                TabStop = false
            };
            closeButton.FlatAppearance.BorderSize = 0;
            closeButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(232, 238, 247);
            closeButton.FlatAppearance.MouseDownBackColor = Color.FromArgb(216, 226, 242);
            closeButton.Click += (sender, args) => Close();
            Controls.Add(closeButton);

            titleLabel = new Label
            {
                Text = "v2rayN Fast Picker",
                Location = new Point(39, 8),
                Size = new Size(210, 18),
                ForeColor = Color.FromArgb(92, 98, 110),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Regular, GraphicsUnit.Point)
            };
            Controls.Add(titleLabel);

            speedButton = new Button
            {
                Text = "测速 / Test",
                Location = new Point(14, 32),
                Size = new Size(266, 28),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            StyleButton(speedButton, true);
            speedButton.Click += async (sender, args) => await RunSpeedTestAsync();
            Controls.Add(speedButton);

            statusLabel = new Label
            {
                Text = "准备好了 / Ready",
                Location = new Point(15, 66),
                Size = new Size(264, 24),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = true,
                ForeColor = Color.FromArgb(65, 72, 84)
            };
            Controls.Add(statusLabel);

            nodeButtons = new Button[3];
            for (int i = 0; i < nodeButtons.Length; i++)
            {
                var button = new Button
                {
                    Enabled = false,
                    Text = "等待结果 / Waiting",
                    Location = new Point(14, 94 + i * 29),
                    Size = new Size(266, 25),
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                    TextAlign = ContentAlignment.MiddleLeft
                };
                StyleButton(button, false);
                int index = i;
                button.Click += async (sender, args) => await SelectNodeAsync(index);
                nodeButtons[i] = button;
                Controls.Add(button);
            }

            MouseDown += BeginDrag;
            MouseMove += DragWindow;
            MouseUp += EndDrag;
            statusLabel.MouseDown += BeginDrag;
            statusLabel.MouseMove += DragWindow;
            statusLabel.MouseUp += EndDrag;
            titleLabel.MouseDown += BeginDrag;
            titleLabel.MouseMove += DragWindow;
            titleLabel.MouseUp += EndDrag;

            dockTimer = new System.Windows.Forms.Timer { Interval = 260 };
            dockTimer.Tick += (sender, args) => UpdateDockVisibility();
            dockTimer.Start();

            ApplyRoundedRegion();
        }

        private static Icon LoadAppIcon()
        {
            try
            {
                var icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (icon != null)
                {
                    return icon;
                }
            }
            catch
            {
            }

            return SystemIcons.Application;
        }

        private async Task RunSpeedTestAsync()
        {
            SetBusy(true);
            latestResults = new List<NodeResult>();
            UpdateNodeButtons();

            try
            {
                var results = await Task.Run(() => controller.SpeedTestAndReadTopNodes());
                latestResults = results;
                UpdateNodeButtons();
                SetStatus(results.Count == 0 ? "没有读到结果 / No usable result" : "完成，请选择节点 / Done, choose a node");
            }
            catch (Exception ex)
            {
                SetStatus(ex.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private async Task SelectNodeAsync(int index)
        {
            if (index < 0 || index >= latestResults.Count)
            {
                return;
            }

            SetBusy(true);
            Hide();
            try
            {
                var node = latestResults[index];
                var activeNode = await Task.Run(() => controller.SelectNode(node));
                Show();
                TopMost = true;
                SetStatus("当前活动 / Active: " + activeNode);
            }
            catch (Exception ex)
            {
                Show();
                TopMost = true;
                SetStatus(ex.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void UpdateNodeButtons()
        {
            for (int i = 0; i < nodeButtons.Length; i++)
            {
                if (i < latestResults.Count)
                {
                    nodeButtons[i].Text = string.Format(CultureInfo.InvariantCulture, "{0}. {1}  -  {2} ms", i + 1, latestResults[i].DisplayName, latestResults[i].LatencyMs);
                    nodeButtons[i].Enabled = true;
                }
                else
                {
                    nodeButtons[i].Text = "等待结果 / Waiting";
                    nodeButtons[i].Enabled = false;
                }
            }
        }

        private void SetBusy(bool busy)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action<bool>(SetBusy), busy);
                return;
            }

            speedButton.Enabled = !busy;
            foreach (var button in nodeButtons)
            {
                button.Enabled = !busy && latestResults.Any(r => button.Text.Contains(r.DisplayName));
            }
        }

        private void SetStatus(string text)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action<string>(SetStatus), text);
                return;
            }

            statusLabel.Text = text;
        }

        private void BeginDrag(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                dragStart = e.Location;
            }
        }

        private void DragWindow(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Left += e.X - dragStart.X;
                Top += e.Y - dragStart.Y;
            }
        }

        private void EndDrag(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                SnapIfNearEdge();
            }
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            ApplyRoundedRegion();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), 12))
            using (var border = new Pen(Color.FromArgb(210, 214, 220)))
            {
                e.Graphics.DrawPath(border, path);
            }

            if (edgeHidden)
            {
                DrawHiddenEdgeAccent(e.Graphics);
            }
        }

        private void StyleButton(Button button, bool primary)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = primary ? Color.FromArgb(196, 202, 211) : Color.FromArgb(218, 222, 228);
            button.BackColor = primary ? Color.FromArgb(255, 255, 255) : Color.FromArgb(250, 251, 253);
            button.ForeColor = Color.FromArgb(25, 31, 40);
            button.Font = new Font("Microsoft YaHei UI", 8.5F, primary ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
            button.Cursor = Cursors.Hand;
        }

        private void ApplyRoundedRegion()
        {
            using (var path = RoundedRect(new Rectangle(0, 0, Width, Height), 12))
            {
                Region = new Region(path);
            }
            Invalidate();
        }

        private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int diameter = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void SnapIfNearEdge()
        {
            var area = Screen.FromControl(this).WorkingArea;
            dockEdge = DockEdge.None;

            if (Left <= area.Left + SnapDistance)
            {
                Left = area.Left;
                dockEdge = DockEdge.Left;
            }
            else if (Right >= area.Right - SnapDistance || Cursor.Position.X >= area.Right - SnapDistance)
            {
                Left = area.Right - Width;
                dockEdge = DockEdge.Right;
            }

            if (Top <= area.Top + SnapDistance)
            {
                Top = area.Top;
                dockEdge = DockEdge.Top;
            }
            else if (Bottom >= area.Bottom - SnapDistance || Cursor.Position.Y >= area.Bottom - SnapDistance)
            {
                Top = area.Bottom - Height;
                dockEdge = DockEdge.Bottom;
            }

            if (dockEdge != DockEdge.None)
            {
                expandedBounds = Bounds;
                edgeHidden = false;
            }
        }

        private void DrawHiddenEdgeAccent(Graphics graphics)
        {
            Rectangle strip;
            switch (dockEdge)
            {
                case DockEdge.Left:
                    strip = new Rectangle(Width - VisibleDockStrip, 0, VisibleDockStrip, Height);
                    break;
                case DockEdge.Right:
                    strip = new Rectangle(0, 0, VisibleDockStrip, Height);
                    break;
                case DockEdge.Top:
                    strip = new Rectangle(0, Height - VisibleDockStrip, Width, VisibleDockStrip);
                    break;
                case DockEdge.Bottom:
                    strip = new Rectangle(0, 0, Width, VisibleDockStrip);
                    break;
                default:
                    return;
            }

            using (var shadow = new SolidBrush(Color.FromArgb(90, 24, 40, 72)))
            using (var glow = new SolidBrush(Color.FromArgb(140, 0, 168, 255)))
            using (var core = new SolidBrush(Color.FromArgb(0, 122, 255)))
            {
                graphics.FillRectangle(shadow, strip);
                Rectangle glowRect = strip;
                Rectangle coreRect = strip;
                switch (dockEdge)
                {
                    case DockEdge.Left:
                        glowRect.Width = Math.Max(1, strip.Width - 1);
                        glowRect.X = strip.Right - glowRect.Width;
                        coreRect.Width = 3;
                        coreRect.X = strip.Right - coreRect.Width;
                        break;
                    case DockEdge.Right:
                        glowRect.Width = Math.Max(1, strip.Width - 1);
                        coreRect.Width = 3;
                        break;
                    case DockEdge.Top:
                        glowRect.Height = Math.Max(1, strip.Height - 1);
                        glowRect.Y = strip.Bottom - glowRect.Height;
                        coreRect.Height = 3;
                        coreRect.Y = strip.Bottom - coreRect.Height;
                        break;
                    case DockEdge.Bottom:
                        glowRect.Height = Math.Max(1, strip.Height - 1);
                        coreRect.Height = 3;
                        break;
                }

                graphics.FillRectangle(glow, glowRect);
                graphics.FillRectangle(core, coreRect);
            }
        }

        private void UpdateDockVisibility()
        {
            if (dockEdge == DockEdge.None || !Visible)
            {
                return;
            }

            bool mouseInside = Bounds.Contains(Cursor.Position);
            if (!edgeHidden && !mouseInside)
            {
                HideToEdge();
            }
            else if (edgeHidden && mouseInside)
            {
                ShowFromEdge();
            }
        }

        private void HideToEdge()
        {
            expandedBounds = edgeHidden ? expandedBounds : Bounds;
            var area = Screen.FromControl(this).WorkingArea;
            switch (dockEdge)
            {
                case DockEdge.Left:
                    Left = area.Left - Width + VisibleDockStrip;
                    break;
                case DockEdge.Right:
                    Left = area.Right - VisibleDockStrip;
                    break;
                case DockEdge.Top:
                    Top = area.Top - Height + VisibleDockStrip;
                    break;
                case DockEdge.Bottom:
                    Top = area.Bottom - VisibleDockStrip;
                    break;
            }
            edgeHidden = true;
        }

        private void ShowFromEdge()
        {
            if (expandedBounds.Width > 0 && expandedBounds.Height > 0)
            {
                Bounds = expandedBounds;
            }
            edgeHidden = false;
        }
    }

    internal enum DockEdge
    {
        None,
        Left,
        Right,
        Top,
        Bottom
    }

    internal sealed class V2rayNController
    {
        private const int ShowWindowRestore = 9;
        private readonly Action<string> status;
        private readonly string diagnosticsPath;

        public V2rayNController(Action<string> status)
        {
            this.status = status;
            diagnosticsPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "V2rayNFastPicker-diagnostics.txt");
        }

        public List<NodeResult> SpeedTestAndReadTopNodes()
        {
            status("查找 v2rayN / Finding v2rayN...");
            IntPtr window = FindOrStartV2rayNWindow();
            if (window == IntPtr.Zero)
            {
                throw new InvalidOperationException("找不到主窗口 / Main window not found. Please open v2rayN from tray and retry.");
            }

            Activate(window);
            status("全选当前分组 / Selecting group...");
            Thread.Sleep(500);
            SendKeys.SendWait("^a");
            Thread.Sleep(250);

            status("执行 Ctrl+R 测速 / Testing...");
            SendKeys.SendWait("^r");
            Thread.Sleep(1200);

            status("等待结果稳定 / Waiting...");
            var rows = WaitForRows(window, TimeSpan.FromSeconds(35));
            var top = rows
                .Where(r => r.LatencyMs > 0)
                .Where(r => !IsStatusOnlyResult(r))
                .GroupBy(r => r.DisplayName)
                .Select(g => g.OrderBy(r => r.LatencyMs).First())
                .OrderBy(r => r.LatencyMs)
                .Take(3)
                .ToList();

            if (top.Count < 3)
            {
                WriteDiagnostics(window, rows);
            }

            if (top.Count == 0)
            {
                throw new InvalidOperationException("没有读到结果 / No result. Diagnostics: " + diagnosticsPath);
            }

            return top;
        }

        public string WriteDiagnostics()
        {
            status("生成诊断 / Writing diagnostics...");
            IntPtr window = FindOrStartV2rayNWindow();
            if (window == IntPtr.Zero)
            {
                throw new InvalidOperationException("找不到主窗口 / Main window not found. Open v2rayN from tray.");
            }

            Activate(window);
            Thread.Sleep(300);
            WriteDiagnostics(window, ReadRows(window));
            return diagnosticsPath;
        }

        public string SelectNode(NodeResult target)
        {
            status("查找窗口 / Finding window...");
            IntPtr window = FindOrStartV2rayNWindow();
            if (window == IntPtr.Zero)
            {
                throw new InvalidOperationException("找不到主窗口 / Main window not found. Open v2rayN from tray.");
            }

            Activate(window);
            Thread.Sleep(400);
            status("定位节点 / Locating: " + target.DisplayName);
            var element = FindRowElement(window, target);
            if (element == null)
            {
                throw new InvalidOperationException("找不到节点 / Node not found. Test again and retry.");
            }

            ClickTargetRow(window, element);
            Thread.Sleep(800);

            string active = ReadActiveNode(window);
            if (IsTargetActive(active, target))
            {
                status("已切换 / Active: " + active);
                return active;
            }

            if (!string.IsNullOrWhiteSpace(active))
            {
                throw new InvalidOperationException("切换失败 / Still active: " + active);
            }

            if (string.IsNullOrWhiteSpace(active))
            {
                throw new InvalidOperationException("切换失败 / Could not confirm active node.");
            }

            throw new InvalidOperationException("切换失败 / Could not switch focus.");
        }

        private static bool IsTargetActive(string active, NodeResult target)
        {
            if (string.IsNullOrWhiteSpace(active))
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(target.Address) && active.IndexOf(target.Address, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            return active.IndexOf(target.DisplayName, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static List<NodeResult> WaitForRows(IntPtr window, TimeSpan timeout)
        {
            var deadline = DateTime.UtcNow + timeout;
            List<NodeResult> best = new List<NodeResult>();
            int stableReads = 0;
            int lastCount = -1;

            while (DateTime.UtcNow < deadline)
            {
                var current = ReadRows(window);
                if (current.Count > 0)
                {
                    if (current.Count == lastCount)
                    {
                        stableReads++;
                    }
                    else
                    {
                        stableReads = 0;
                        lastCount = current.Count;
                    }

                    best = current;
                    if (stableReads >= 2)
                    {
                        return best;
                    }
                }

                Thread.Sleep(2500);
            }

            return best;
        }

        private static List<NodeResult> ReadRows(IntPtr window)
        {
            var root = AutomationElement.FromHandle(window);
            if (root == null)
            {
                return new List<NodeResult>();
            }

            var all = root.FindAll(TreeScope.Descendants, Condition.TrueCondition);
            var dataGridRows = ParseAvaloniaDataGrid(all);
            if (dataGridRows.Count > 0)
            {
                return dataGridRows;
            }

            var candidates = new List<AutomationElement>();
            foreach (AutomationElement element in all)
            {
                if (IsRowLike(element))
                {
                    candidates.Add(element);
                }
            }

            var parsed = candidates
                .Select(ParseNodeResult)
                .Where(r => r != null)
                .Cast<NodeResult>()
                .GroupBy(r => r.RawText)
                .Select(g => g.First())
                .ToList();

            if (parsed.Count > 0)
            {
                return parsed;
            }

            return ParseLooseElements(all);
        }

        private static AutomationElement FindRowElement(IntPtr window, NodeResult target)
        {
            var root = AutomationElement.FromHandle(window);
            if (root == null)
            {
                return null;
            }

            var all = root.FindAll(TreeScope.Descendants, Condition.TrueCondition);
            var addressElement = FindTextElement(all, target.Address);
            if (addressElement != null)
            {
                return FindClickableCell(addressElement);
            }

            foreach (AutomationElement element in all)
            {
                if (!IsRowLike(element))
                {
                    continue;
                }

                var text = GetElementText(element);
                if (ContainsSameNode(text, target))
                {
                    return element;
                }
            }

            return null;
        }

        private static AutomationElement FindTextElement(AutomationElementCollection all, string exactName)
        {
            if (string.IsNullOrWhiteSpace(exactName))
            {
                return null;
            }

            foreach (AutomationElement element in all)
            {
                string name = element.Current.Name ?? string.Empty;
                if (string.Equals(name.Trim(), exactName.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return element;
                }
            }

            return null;
        }

        private static AutomationElement FindClickableCell(AutomationElement element)
        {
            var walker = TreeWalker.ControlViewWalker;
            AutomationElement current = element;
            for (int i = 0; i < 6 && current != null; i++)
            {
                string className = current.Current.ClassName ?? string.Empty;
                if (string.Equals(className, "DataGridCell", StringComparison.OrdinalIgnoreCase))
                {
                    return current;
                }

                current = walker.GetParent(current);
            }

            return element;
        }

        private static List<NodeResult> ParseAvaloniaDataGrid(AutomationElementCollection all)
        {
            var cells = new List<string>();
            foreach (AutomationElement element in all)
            {
                if (element.Current.ControlType != ControlType.Text)
                {
                    continue;
                }

                AddCell(cells, element.Current.Name);
            }

            int header = FindHeaderEnd(cells);
            if (header < 0)
            {
                return new List<NodeResult>();
            }

            var rows = new List<NodeResult>();
            int i = header + 1;
            while (i < cells.Count - 6)
            {
                if (!IsGridRowStart(cells, i))
                {
                    i++;
                    continue;
                }

                int rowStart = i;
                string type = cells[i + 1];
                i += 2;
                if (i < cells.Count && string.Equals(cells[i], "活动", StringComparison.OrdinalIgnoreCase))
                {
                    i++;
                }

                if (i + 3 >= cells.Count)
                {
                    break;
                }

                string alias = cells[i++];
                string address = cells[i++];
                string port = cells[i++];
                string transport = cells[i++];
                int nextRow = FindNextGridRowStart(cells, i);
                if (nextRow < 0)
                {
                    nextRow = cells.Count;
                }

                int latency = -1;
                for (int j = i; j < nextRow; j++)
                {
                    int value;
                    if (int.TryParse(cells[j], NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value > 0)
                    {
                        latency = value;
                        break;
                    }
                }

                if (latency > 0 && LooksLikeNodeName(alias))
                {
                    string display = alias;
                    if (!string.IsNullOrWhiteSpace(address))
                    {
                        display = alias + " @ " + address;
                    }

                    string raw = string.Join(" | ", cells.Skip(rowStart).Take(nextRow - rowStart).ToArray());
                    rows.Add(new NodeResult(TrimName(display), latency, raw, address));
                }

                i = Math.Max(nextRow, rowStart + 1);
            }

            return rows
                .GroupBy(r => r.Address + "|" + r.DisplayName)
                .Select(g => g.OrderBy(r => r.LatencyMs).First())
                .ToList();
        }

        private static string ReadActiveNode(IntPtr window)
        {
            var root = AutomationElement.FromHandle(window);
            if (root == null)
            {
                return string.Empty;
            }

            var all = root.FindAll(TreeScope.Descendants, Condition.TrueCondition);
            var cells = new List<string>();
            foreach (AutomationElement element in all)
            {
                if (element.Current.ControlType == ControlType.Text)
                {
                    AddCell(cells, element.Current.Name);
                }
            }

            string activeFromGrid = ReadActiveNodeFromCells(cells);
            if (!string.IsNullOrWhiteSpace(activeFromGrid))
            {
                return activeFromGrid;
            }

            foreach (var cell in cells)
            {
                if (cell.StartsWith("[", StringComparison.Ordinal) && cell.Contains("]") && cell.Contains("(") && cell.Contains(")"))
                {
                    return cell;
                }
            }

            return string.Empty;
        }

        private static string ReadActiveNodeFromCells(List<string> cells)
        {
            int header = FindHeaderEnd(cells);
            if (header < 0)
            {
                return string.Empty;
            }

            int i = header + 1;
            while (i < cells.Count - 6)
            {
                if (!IsGridRowStart(cells, i))
                {
                    i++;
                    continue;
                }

                i += 2;
                bool active = false;
                if (i < cells.Count && string.Equals(cells[i], "活动", StringComparison.OrdinalIgnoreCase))
                {
                    active = true;
                    i++;
                }

                if (i + 3 >= cells.Count)
                {
                    break;
                }

                string alias = cells[i++];
                string address = cells[i++];
                i += 2;
                int nextRow = FindNextGridRowStart(cells, i);
                if (nextRow < 0)
                {
                    nextRow = cells.Count;
                }

                if (active)
                {
                    int latency = -1;
                    for (int j = i; j < nextRow; j++)
                    {
                        int value;
                        if (int.TryParse(cells[j], NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value > 0)
                        {
                            latency = value;
                            break;
                        }
                    }

                    string summary = alias;
                    if (!string.IsNullOrWhiteSpace(address))
                    {
                        summary += " @ " + address;
                    }

                    if (latency > 0)
                    {
                        summary += " - " + latency.ToString(CultureInfo.InvariantCulture) + " ms";
                    }

                    return TrimName(summary);
                }

                i = nextRow;
            }

            return string.Empty;
        }

        private static int FindHeaderEnd(List<string> cells)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                if (string.Equals(cells[i], "总下载", StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return -1;
        }

        private static int FindNextGridRowStart(List<string> cells, int start)
        {
            for (int i = start; i < cells.Count - 1; i++)
            {
                if (IsGridRowStart(cells, i))
                {
                    return i;
                }
            }

            return -1;
        }

        private static bool IsGridRowStart(List<string> cells, int index)
        {
            int rowNumber;
            return index >= 0
                && index < cells.Count - 1
                && int.TryParse(cells[index], NumberStyles.Integer, CultureInfo.InvariantCulture, out rowNumber)
                && rowNumber > 0
                && IsKnownNodeType(cells[index + 1]);
        }

        private static bool IsKnownNodeType(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            string normalized = value.Trim().ToLowerInvariant();
            return normalized == "vless"
                || normalized == "vmess"
                || normalized == "trojan"
                || normalized == "shadowsocks"
                || normalized == "socks"
                || normalized == "http"
                || normalized == "hysteria2"
                || normalized == "hysteria"
                || normalized == "tuic"
                || normalized == "wireguard";
        }

        private static bool IsRowLike(AutomationElement element)
        {
            var type = element.Current.ControlType;
            if (type == ControlType.DataItem || type == ControlType.ListItem || type == ControlType.Custom)
            {
                return true;
            }

            var className = element.Current.ClassName ?? string.Empty;
            return className.IndexOf("Row", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static List<NodeResult> ParseLooseElements(AutomationElementCollection all)
        {
            var results = new List<NodeResult>();
            foreach (AutomationElement element in all)
            {
                string text = GetElementText(element);
                if (string.IsNullOrWhiteSpace(text))
                {
                    continue;
                }

                int latency = ParseLatencyMs(text);
                if (latency <= 0)
                {
                    continue;
                }

                if (LooksLikeStatusText(text))
                {
                    continue;
                }

                string name = PickNameFromLooseText(text);
                if (!string.IsNullOrWhiteSpace(name))
                {
                    results.Add(new NodeResult(name, latency, text, string.Empty));
                }
            }

            return results
                .GroupBy(r => r.RawText)
                .Select(g => g.First())
                .ToList();
        }

        private static NodeResult ParseNodeResult(AutomationElement row)
        {
            string text = GetElementText(row);
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            if (LooksLikeStatusText(text))
            {
                return null;
            }

            int latency = ParseLatencyMs(text);
            if (latency <= 0)
            {
                return null;
            }

            string name = PickDisplayName(row, text);
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            return new NodeResult(name, latency, text, string.Empty);
        }

        private static bool IsStatusOnlyResult(NodeResult result)
        {
            return LooksLikeStatusText(result.RawText) || LooksLikeStatusText(result.DisplayName);
        }

        private static bool LooksLikeStatusText(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            string lower = text.ToLowerInvariant();
            if (lower.Contains("proxy") && (lower.Contains("b/s") || lower.Contains("↑") || lower.Contains("↓")))
            {
                return true;
            }

            if ((lower.Contains("speed") || lower.Contains("traffic")) && (lower.Contains("b/s") || lower.Contains("kb/s") || lower.Contains("mb/s")))
            {
                return true;
            }

            return false;
        }

        private static string GetElementText(AutomationElement element)
        {
            var parts = new List<string>();
            AddIfUseful(parts, element.Current.Name);

            var children = element.FindAll(TreeScope.Descendants, Condition.TrueCondition);
            foreach (AutomationElement child in children)
            {
                AddIfUseful(parts, child.Current.Name);
                object pattern;
                if (child.TryGetCurrentPattern(ValuePattern.Pattern, out pattern))
                {
                    AddIfUseful(parts, ((ValuePattern)pattern).Current.Value);
                }
            }

            return string.Join(" | ", parts.Distinct(StringComparer.OrdinalIgnoreCase));
        }

        private static void AddIfUseful(List<string> parts, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            value = Regex.Replace(value.Trim(), "\\s+", " ");
            if (value.Length > 0 && !parts.Contains(value, StringComparer.OrdinalIgnoreCase))
            {
                parts.Add(value);
            }
        }

        private static void AddCell(List<string> cells, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            value = Regex.Replace(value.Trim(), "\\s+", " ");
            if (value.Length > 0)
            {
                cells.Add(value);
            }
        }

        private static int ParseLatencyMs(string text)
        {
            var lower = text.ToLowerInvariant();
            if (lower.Contains("timeout") || lower.Contains("fail") || lower.Contains("失败") || lower.Contains("超时"))
            {
                return -1;
            }

            var matches = Regex.Matches(text, @"(?<![\d.])(\d{1,6})(?:\.\d+)?\s*(?:ms|毫秒)", RegexOptions.IgnoreCase);
            if (matches.Count == 0)
            {
                return -1;
            }

            return matches
                .Cast<Match>()
                .Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture))
                .Where(v => v > 0)
                .DefaultIfEmpty(-1)
                .Min();
        }

        private static string PickDisplayName(AutomationElement row, string text)
        {
            var cells = new List<string>();
            AddIfUseful(cells, row.Current.Name);
            var children = row.FindAll(TreeScope.Descendants, Condition.TrueCondition);
            foreach (AutomationElement child in children)
            {
                AddIfUseful(cells, child.Current.Name);
            }

            foreach (var cell in cells)
            {
                if (LooksLikeNodeName(cell))
                {
                    return TrimName(cell);
                }
            }

            var firstPart = text.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(TrimName)
                .FirstOrDefault(LooksLikeNodeName);
            return firstPart ?? TrimName(text);
        }

        private static string PickNameFromLooseText(string text)
        {
            var parts = text.Split(new[] { '|', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(TrimName)
                .Where(LooksLikeNodeName)
                .Where(p => ParseLatencyMs(p) <= 0)
                .ToList();

            var likely = parts.FirstOrDefault(p =>
                p.IndexOf("vmess", StringComparison.OrdinalIgnoreCase) < 0 &&
                p.IndexOf("vless", StringComparison.OrdinalIgnoreCase) < 0 &&
                p.IndexOf("trojan", StringComparison.OrdinalIgnoreCase) < 0 &&
                p.IndexOf("shadowsocks", StringComparison.OrdinalIgnoreCase) < 0);

            return likely ?? parts.FirstOrDefault();
        }

        private static bool LooksLikeNodeName(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            text = text.Trim();
            if (text.Length < 2)
            {
                return false;
            }

            if (Regex.IsMatch(text, @"^\d+(?:\.\d+)?\s*ms$", RegexOptions.IgnoreCase))
            {
                return false;
            }

            if (Regex.IsMatch(text, @"^\d+$"))
            {
                return false;
            }

            string lower = text.ToLowerInvariant();
            return !(lower == "true" || lower == "false" || lower.Contains("timeout") || lower.Contains("fail"));
        }

        private static string TrimName(string name)
        {
            name = Regex.Replace(name ?? string.Empty, @"\s+", " ").Trim();
            return name.Length > 80 ? name.Substring(0, 77) + "..." : name;
        }

        private static bool ContainsSameNode(string rowText, NodeResult target)
        {
            return rowText.IndexOf(target.DisplayName.Replace("...", string.Empty), StringComparison.OrdinalIgnoreCase) >= 0
                || rowText.IndexOf(target.RawText.Split('|')[0].Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void WriteDiagnostics(IntPtr window, List<NodeResult> parsedRows)
        {
            var lines = new List<string>();
            lines.Add("V2rayNFastPicker diagnostics");
            lines.Add("Time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            lines.Add("Window: " + window);
            lines.Add("WindowTitle: " + GetWindowText(window));
            lines.Add("WindowClass: " + GetClassName(window));
            lines.Add("");
            lines.Add("Parsed rows: " + parsedRows.Count.ToString(CultureInfo.InvariantCulture));
            foreach (var row in parsedRows.OrderBy(r => r.LatencyMs).Take(20))
            {
                lines.Add(string.Format(CultureInfo.InvariantCulture, "- {0} ms | {1} | {2}", row.LatencyMs, row.DisplayName, row.RawText));
            }

            lines.Add("");
            lines.Add("Automation text elements:");
            var root = AutomationElement.FromHandle(window);
            if (root == null)
            {
                lines.Add("Automation root is null.");
            }
            else
            {
                var all = root.FindAll(TreeScope.Descendants, Condition.TrueCondition);
                lines.Add("Element count: " + all.Count.ToString(CultureInfo.InvariantCulture));
                int written = 0;
                foreach (AutomationElement element in all)
                {
                    string text = SafeElementLine(element);
                    if (string.IsNullOrWhiteSpace(text))
                    {
                        continue;
                    }

                    lines.Add(text);
                    written++;
                    if (written >= 400)
                    {
                        lines.Add("... truncated after 400 text elements ...");
                        break;
                    }
                }
            }

            System.IO.File.WriteAllLines(diagnosticsPath, lines.ToArray(), Encoding.UTF8);
        }

        private static string SafeElementLine(AutomationElement element)
        {
            try
            {
                string name = element.Current.Name ?? string.Empty;
                object pattern;
                string value = string.Empty;
                if (element.TryGetCurrentPattern(ValuePattern.Pattern, out pattern))
                {
                    value = ((ValuePattern)pattern).Current.Value ?? string.Empty;
                }

                if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(value))
                {
                    return string.Empty;
                }

                return string.Format(
                    CultureInfo.InvariantCulture,
                    "[{0}] class={1} name={2} value={3}",
                    element.Current.ControlType.ProgrammaticName,
                    element.Current.ClassName,
                    CleanForLog(name),
                    CleanForLog(value));
            }
            catch (ElementNotAvailableException)
            {
                return string.Empty;
            }
        }

        private static string CleanForLog(string value)
        {
            value = Regex.Replace(value ?? string.Empty, "\\s+", " ").Trim();
            return value.Length > 240 ? value.Substring(0, 237) + "..." : value;
        }

        private static void SelectElement(AutomationElement element)
        {
            object pattern;
            if (element.TryGetCurrentPattern(SelectionItemPattern.Pattern, out pattern))
            {
                ((SelectionItemPattern)pattern).Select();
                return;
            }

            element.SetFocus();
        }

        private static void ClickElement(AutomationElement element)
        {
            var rect = element.Current.BoundingRectangle;
            if (rect.IsEmpty || rect.Width <= 0 || rect.Height <= 0)
            {
                element.SetFocus();
                return;
            }

            int x = (int)(rect.Left + rect.Width / 2);
            int y = (int)(rect.Top + rect.Height / 2);
            SetCursorPos(x, y);
            mouse_event(MouseEventLeftDown | MouseEventLeftUp, x, y, 0, UIntPtr.Zero);
        }

        private static void ClickTargetRow(IntPtr window, AutomationElement targetElement)
        {
            POINT originalCursor;
            GetCursorPos(out originalCursor);
            var targetRect = targetElement.Current.BoundingRectangle;
            var windowRect = AutomationElement.FromHandle(window).Current.BoundingRectangle;
            try
            {
                if (targetRect.IsEmpty || targetRect.Width <= 0 || targetRect.Height <= 0)
                {
                    SelectElement(targetElement);
                    SendKeys.SendWait("{ENTER}");
                    return;
                }

                int y = (int)(targetRect.Top + targetRect.Height / 2);
                int leftAreaX = windowRect.IsEmpty ? (int)(targetRect.Left - 180) : (int)(windowRect.Left + 150);
                int aliasAreaX = (int)Math.Max(leftAreaX, targetRect.Left - 180);

                ClickAt(aliasAreaX, y);
                Thread.Sleep(180);
                SendKeys.SendWait("{ENTER}");
            }
            finally
            {
                SetCursorPos(originalCursor.X, originalCursor.Y);
            }
        }

        private static void ClickAt(int x, int y)
        {
            SetCursorPos(x, y);
            mouse_event(MouseEventLeftDown | MouseEventLeftUp, x, y, 0, UIntPtr.Zero);
        }

        private static void DoubleClickElement(AutomationElement element)
        {
            var rect = element.Current.BoundingRectangle;
            if (rect.IsEmpty || rect.Width <= 0 || rect.Height <= 0)
            {
                SendKeys.SendWait("{ENTER}");
                return;
            }

            int x = (int)(rect.Left + rect.Width / 2);
            int y = (int)(rect.Top + rect.Height / 2);
            SetCursorPos(x, y);
            mouse_event(MouseEventLeftDown | MouseEventLeftUp, x, y, 0, UIntPtr.Zero);
            Thread.Sleep(120);
            mouse_event(MouseEventLeftDown | MouseEventLeftUp, x, y, 0, UIntPtr.Zero);
        }

        private static void Activate(IntPtr window)
        {
            ShowWindow(window, ShowWindowRestore);
            SetForegroundWindow(window);
        }

        private static IntPtr FindV2rayNWindow()
        {
            var processes = Process.GetProcessesByName("v2rayN");
            foreach (var process in processes)
            {
                if (process.MainWindowHandle != IntPtr.Zero)
                {
                    return process.MainWindowHandle;
                }
            }

            var windows = new List<WindowInfo>();
            EnumWindows((handle, lParam) =>
            {
                int pid;
                GetWindowThreadProcessId(handle, out pid);
                if (processes.Any(p => p.Id == pid))
                {
                    windows.Add(new WindowInfo(handle, GetWindowText(handle), GetClassName(handle), IsWindowVisible(handle)));
                }

                return true;
            }, IntPtr.Zero);

            return windows
                .Where(w => w.Visible)
                .OrderByDescending(w => w.Title.IndexOf("v2ray", StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(w => w.Handle)
                .FirstOrDefault();
        }

        private IntPtr FindOrStartV2rayNWindow()
        {
            IntPtr window = FindV2rayNWindow();
            if (window != IntPtr.Zero)
            {
                return window;
            }

            string exePath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "v2rayN.exe");
            if (!System.IO.File.Exists(exePath))
            {
                throw new InvalidOperationException("找不到 v2rayN / v2rayN.exe not found in this folder.");
            }

            if (Process.GetProcessesByName("v2rayN").Length == 0)
            {
                status("启动 v2rayN / Starting...");
            }
            else
            {
                status("唤起 v2rayN / Opening from tray...");
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = exePath,
                WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory,
                UseShellExecute = true
            });

            DateTime deadline = DateTime.UtcNow.AddSeconds(12);
            while (DateTime.UtcNow < deadline)
            {
                Thread.Sleep(600);
                window = FindV2rayNWindow();
                if (window != IntPtr.Zero)
                {
                    return window;
                }
            }

            return IntPtr.Zero;
        }

        private static string GetWindowText(IntPtr handle)
        {
            var builder = new StringBuilder(512);
            GetWindowText(handle, builder, builder.Capacity);
            return builder.ToString();
        }

        private static string GetClassName(IntPtr handle)
        {
            var builder = new StringBuilder(256);
            GetClassName(handle, builder, builder.Capacity);
            return builder.ToString();
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int GetWindowThreadProcessId(IntPtr hWnd, out int lpdwProcessId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool SetCursorPos(int x, int y);

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, UIntPtr dwExtraInfo);

        private const uint MouseEventLeftDown = 0x0002;
        private const uint MouseEventLeftUp = 0x0004;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct POINT
    {
        public int X;
        public int Y;
    }

    internal sealed class NodeResult
    {
        public NodeResult(string displayName, int latencyMs, string rawText, string address)
        {
            DisplayName = displayName;
            LatencyMs = latencyMs;
            RawText = rawText;
            Address = address ?? string.Empty;
        }

        public string DisplayName { get; private set; }
        public int LatencyMs { get; private set; }
        public string RawText { get; private set; }
        public string Address { get; private set; }
    }

    internal sealed class WindowInfo
    {
        public WindowInfo(IntPtr handle, string title, string className, bool visible)
        {
            Handle = handle;
            Title = title ?? string.Empty;
            ClassName = className ?? string.Empty;
            Visible = visible;
        }

        public IntPtr Handle { get; private set; }
        public string Title { get; private set; }
        public string ClassName { get; private set; }
        public bool Visible { get; private set; }
    }
}
