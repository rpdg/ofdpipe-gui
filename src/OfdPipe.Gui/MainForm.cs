using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using OfdPipe.Core;

namespace OfdPipe.Gui
{
    public partial class MainForm : Form
    {
        private readonly DetectedCli _detected;
        private readonly ConversionSession _session;
        private readonly BindingList<ConversionJob> _binding = new BindingList<ConversionJob>();

        private CancellationTokenSource _cts;
        private List<Guid> _runIds = new List<Guid>();

        private bool _forceClose;
        private bool _closing;

        public MainForm(DetectedCli detected)
        {
            _detected = detected ?? throw new ArgumentNullException(nameof(detected));
            _session = new ConversionSession(new OfdPipeProcessRunner());

            InitializeComponent();
            ConfigureGrid();
            ConfigureDnd();

            _lblVersion.Text = _detected.ProductName;
            SetEngineUIFeatures();

            this.Shown += OnShown;
            this.FormClosing += OnFormClosing;

            UpdateCommands();
        }

        private void SetEngineUIFeatures()
        {
            _lblFontsTitle.Visible = _detected.Engine == CliEngine.Standard;
            _lblFonts.Visible = _detected.Engine == CliEngine.Standard;
        }

        private void ConfigureGrid()
        {
            _grid.AutoGenerateColumns = false;
            _grid.ReadOnly = true;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grid.AllowUserToDeleteRows = false;
            _grid.AllowUserToAddRows = false;
            _grid.MultiSelect = true;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colStatus", HeaderText = "状态", DataPropertyName = "Status",
                FillWeight = 10, ReadOnly = true
            });
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colSource", HeaderText = "源 OFD", DataPropertyName = "SourcePath",
                FillWeight = 30, ReadOnly = true
            });
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colOutput", HeaderText = "输出 PDF", DataPropertyName = "OutputPath",
                FillWeight = 30, ReadOnly = true
            });
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colPage", HeaderText = "页数", DataPropertyName = "PageCount",
                FillWeight = 6, ReadOnly = true
            });
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colElapsed", HeaderText = "耗时", DataPropertyName = "ElapsedMs",
                FillWeight = 8, ReadOnly = true
            });
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colWarn", HeaderText = "警告", DataPropertyName = "WarningCount",
                FillWeight = 6, ReadOnly = true
            });
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colMsg", HeaderText = "说明", DataPropertyName = "Message",
                FillWeight = 30, ReadOnly = true
            });

            _grid.DataSource = _binding;
            _grid.CellFormatting += OnGridCellFormatting;
            _grid.CurrentCellChanged += OnGridSelectionChanged;
            _grid.CellMouseDown += OnGridCellMouseDown;
            _grid.CellDoubleClick += OnGridCellDoubleClick;
        }

        private void ConfigureDnd()
        {
            AllowDrop = true;
            DragEnter += OnDragEnter;
            DragDrop += OnDragDrop;
        }

        private void ConfigureContextMenu()
        {
            var menu = _gridMenu;
            if (menu == null) return;
            menu.Items.Clear();

            var openPdf = new ToolStripMenuItem("打开 PDF", null, (s, e) => OpenSelectedPdf());
            openPdf.Name = "mnuOpenPdf";
            var openFolder = new ToolStripMenuItem("打开所在文件夹", null, (s, e) => OpenSelectedFolder());
            openFolder.Name = "mnuOpenFolder";
            var reconvert = new ToolStripMenuItem("重新转换", null, (s, e) => ReconvertSelected());
            reconvert.Name = "mnuReconvert";
            var copyError = new ToolStripMenuItem("复制错误", null, (s, e) => CopySelectedError());
            copyError.Name = "mnuCopyError";
            var copySrc = new ToolStripMenuItem("复制源路径", null, (s, e) => CopySelectedSource());
            copySrc.Name = "mnuCopySrc";

            menu.Items.Add(openPdf);
            menu.Items.Add(openFolder);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(reconvert);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(copyError);
            menu.Items.Add(copySrc);

            menu.Opening += (s, e) =>
            {
                var job = CurrentJob;
                bool running = _session.IsRunning;
                if (job == null || running) { e.Cancel = true; return; }

                openPdf.Enabled = CanOpenPdf(job);
                openFolder.Enabled = CanOpenFolder(job);
                reconvert.Enabled = IsTerminal(job.Status);
                copyError.Enabled = !string.IsNullOrEmpty(job.ErrorText);
            };
        }

        private async void OnShown(object sender, EventArgs e)
        {
            var runner = new OfdPipeProcessRunner();
            string version = null;
            try
            {
                version = await runner.TryGetVersionAsync(
                    _detected.ExePath, TimeSpan.FromSeconds(3), CancellationToken.None);
            }
            catch
            {
                version = null;
            }

            if (_closing || IsDisposed) return;

            var expected = _detected.ProductName + " " + OfdPipeLocator.ExpectedCliVersion;
            if (string.Equals(version, expected, StringComparison.Ordinal))
                _lblVersion.Text = version;
            else if (!string.IsNullOrEmpty(version))
                _lblVersion.Text = version + "（版本不匹配）"; // 软警告，不阻止
            else
                _lblVersion.Text = _detected.ProductName + "（版本未知）";
        }

        // ——— 命令 ———

        private void OnAddFilesClick(object sender, EventArgs e)
        {
            using (var dlg = new OpenFileDialog
            {
                Multiselect = true,
                Filter = "OFD 文件 (*.ofd)|*.ofd",
                Title = "添加 OFD 文件"
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                AddFiles(dlg.FileNames);
            }
        }

        private void OnAddFolderClick(object sender, EventArgs e)
        {
            using (var dlg = new FolderBrowserDialog { Description = "选择包含 .ofd 文件的文件夹（递归子目录）" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                AddFolder(dlg.SelectedPath);
            }
        }

        private void OnRemoveClick(object sender, EventArgs e)
        {
            if (_session.IsRunning) return;
            var toRemove = _grid.SelectedRows
                .Cast<DataGridViewRow>()
                .Select(r => r.DataBoundItem as ConversionJob)
                .Where(j => j != null && j.Status != JobStatus.Running)
                .ToList();
            foreach (var j in toRemove) _binding.Remove(j);
            UpdateCommands();
        }

        private void OnClearClick(object sender, EventArgs e)
        {
            if (_session.IsRunning) return;
            _binding.Clear();
            _runIds = new List<Guid>(); // 清空后进度条/页脚不得残留旧批次
            UpdateCommands();
        }

        private void OnBrowseClick(object sender, EventArgs e)
        {
            using (var dlg = new FolderBrowserDialog { Description = "选择输出目录（Flatten）" })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    _txtFlatten.Text = dlg.SelectedPath;
            }
        }

        private void OnStartClick(object sender, EventArgs e)
        {
            UpdateCommands(true);

            var options = new ConversionOptions
            {
                OfdPipeExePath = _detected.ExePath,
                Engine = _detected.Engine,
                OutputMode = _radSidecar.Checked ? OutputMode.Sidecar : OutputMode.Flatten,
                FlattenDirectory = _txtFlatten.Text,
                SkipExisting = _chkSkip.Checked
            };

            try
            {
                if (options.OutputMode == OutputMode.Flatten)
                {
                    var dir = options.FlattenDirectory?.Trim();
                    if (string.IsNullOrEmpty(dir))
                    {
                        MessageBox.Show(this, "请先选择输出目录。", "OfdPipe.Gui");
                        UpdateCommands(false); // 恢复被 runningHint 禁用的控件
                        return;
                    }
                    options.FlattenDirectory = Path.GetFullPath(dir);
                    Directory.CreateDirectory(options.FlattenDirectory);
                }

                OutputPathResolver.Apply(_binding.ToList(), options);

                // 本轮快照
                _runIds = _binding.Where(j => j.Status == JobStatus.Pending).Select(j => j.Id).ToList();

                _cts = new CancellationTokenSource();
                var progress = new Progress<ConversionJob>(OnJobUpdated); // 必须在 UI 线程构造

                _ = RunAsyncCore(options, progress);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "OfdPipe.Gui");
                UpdateCommands(false);
            }
        }

        private async Task RunAsyncCore(ConversionOptions options, IProgress<ConversionJob> progress)
        {
            try
            {
                await _session.RunAsync(_binding.ToList(), options, progress, _cts.Token);
            }
            catch (Exception ex) when (!_closing)
            {
                MessageBox.Show(this, ex.Message, "OfdPipe.Gui");
            }
            finally
            {
                if (_cts != null) { _cts.Dispose(); _cts = null; }
                UpdateCommands();
            }
        }

        private void OnCancelClick(object sender, EventArgs e)
        {
            var r = MessageBox.Show(this,
                "正在转换。取消将中止当前文件。若正在覆盖已有 PDF，原文件可能已损坏且无法恢复。确定取消？",
                "OfdPipe.Gui", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (r != DialogResult.Yes) return;

            _cts?.Cancel();
        }

        private void OnRetryClick(object sender, EventArgs e)
        {
            if (_session.IsRunning) return;
            ResetJobs(j => j.Status == JobStatus.Failed || j.Status == JobStatus.Cancelled);
        }

        private void ReconvertSelected()
        {
            var selected = _grid.SelectedRows
                .Cast<DataGridViewRow>()
                .Select(r => r.DataBoundItem as ConversionJob)
                .Where(j => j != null);
            ResetJobs(j => IsTerminal(j.Status), selected);
        }

        /// <summary>
        /// 批量重置作业为 Pending（清结果字段）。挂起 BindingList 事件，一次 ResetBindings，
        /// 避免对多行连发 ClearResultFields 造成网格刷新生效（J9 事件风暴抑制）。
        /// </summary>
        private void ResetJobs(Func<ConversionJob, bool> predicate, IEnumerable<ConversionJob> source = null)
        {
            var jobs = source ?? _binding.Where(predicate);
            _binding.RaiseListChangedEvents = false;
            try
            {
                foreach (var j in jobs)
                {
                    if (!predicate(j)) continue;
                    j.ClearResultFields();
                    j.Status = JobStatus.Pending;
                }
            }
            finally
            {
                _binding.RaiseListChangedEvents = true;
                _binding.ResetBindings();
            }
            UpdateCommands();
        }

        // ——— 添加 / 拖放 / 去重 ———

        private void AddFiles(IEnumerable<string> fullPaths)
        {
            if (_session.IsRunning) return;
            var existing = new HashSet<string>(_binding.Select(j => j.SourcePath), StringComparer.OrdinalIgnoreCase);
            foreach (var p in fullPaths)
            {
                string full;
                try { full = Path.GetFullPath(p); }
                catch { continue; }

                if (!string.Equals(Path.GetExtension(full), ".ofd", StringComparison.OrdinalIgnoreCase)) continue;
                if (!existing.Add(full)) continue;
                _binding.Add(new ConversionJob(Guid.NewGuid(), full));
            }
            UpdateCommands();
        }

        private void AddFolder(string dir)
        {
            if (_session.IsRunning) return;
            var files = CollectOfdFiles(dir);
            if (files.Count == 0)
            {
                _lblFooter.Text = "该文件夹（含子目录）中没有 .ofd 文件";
                return;
            }
            if (files.Count > 5000)
            {
                // 防误点盘符根目录：超大目录给确认，避免一次性灌入几千行
                var r = MessageBox.Show(this,
                    string.Format("该文件夹（含子目录）共找到 {0} 个 .ofd 文件。仍要全部添加吗？", files.Count),
                    "OfdPipe.Gui", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (r != DialogResult.Yes) return;
            }
            AddFiles(files);
        }

        /// <summary>
        /// 递归收集目录树下的全部 .ofd（含子目录）。单个子目录不可访问时跳过、不中断整棵遍历；
        /// 不跟进符号链接/目录联接（防环形死循环）。
        /// </summary>
        private static List<string> CollectOfdFiles(string root)
        {
            var result = new List<string>();
            var stack = new Stack<string>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                string dir = stack.Pop();

                try
                {
                    var attr = File.GetAttributes(dir);
                    if ((attr & FileAttributes.ReparsePoint) != 0) continue; // 不跟进联接/符号链接
                }
                catch { continue; }

                try
                {
                    foreach (var f in Directory.EnumerateFiles(dir, "*.ofd", SearchOption.TopDirectoryOnly))
                        result.Add(f);
                }
                catch { /* 该目录不可枚举：跳过 */ }

                try
                {
                    foreach (var d in Directory.EnumerateDirectories(dir))
                        stack.Push(d);
                }
                catch { /* 该目录不可枚举：跳过 */ }
            }
            return result;
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            e.Effect = _session.IsRunning
                ? DragDropEffects.None
                : (e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None);
        }

        private void OnDragDrop(object sender, DragEventArgs e)
        {
            if (_session.IsRunning) return;
            if (!(e.Data.GetData(DataFormats.FileDrop) is string[] paths)) return;

            foreach (var path in paths)
            {
                try
                {
                    if (Directory.Exists(path)) AddFolder(path);
                    else AddFiles(new[] { path });
                }
                catch { /* 单条失败不中断 */ }
            }
        }

        // ——— 打开 / 复制 ———

        private void OpenSelectedPdf()
        {
            var job = CurrentJob;
            if (job == null || !CanOpenPdf(job)) return;
            TryOpenPdf(job.OutputPath);
        }

        private void OpenSelectedFolder()
        {
            var job = CurrentJob;
            if (job == null || !CanOpenFolder(job)) return; // 门已保证父目录存在
            var output = job.OutputPath;

            try
            {
                Process.Start("explorer.exe", "/select,\"" + output + "\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "OfdPipe.Gui");
            }
        }

        private void CopySelectedError()
        {
            var job = CurrentJob;
            if (job == null || string.IsNullOrEmpty(job.ErrorText)) return;
            try { Clipboard.SetText(job.ErrorText); } catch { }
        }

        private void CopySelectedSource()
        {
            var job = CurrentJob;
            if (job == null || string.IsNullOrEmpty(job.SourcePath)) return;
            try { Clipboard.SetText(job.SourcePath); } catch { }
        }

        private void TryOpenPdf(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (!string.Equals(Path.GetExtension(path), ".pdf", StringComparison.OrdinalIgnoreCase)) return;
            if (!File.Exists(path)) return;
            try
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "OfdPipe.Gui");
            }
        }

        // ——— 事件：网格 ———

        private void OnGridCellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            var col = _grid.Columns[e.ColumnIndex];
            if (col == null) return;
            switch (col.Name)
            {
                case "colStatus":
                    if (e.Value is JobStatus st)
                    {
                        e.Value = JobStatusMapper.ToDisplayName(st);
                        e.FormattingApplied = true;
                    }
                    break;
                case "colElapsed":
                    if (e.Value is int ms)
                    {
                        e.Value = ms + " ms";
                        e.FormattingApplied = true;
                    }
                    else e.Value = string.Empty;
                    break;
                case "colPage":
                    if (e.Value == null) { e.Value = string.Empty; e.FormattingApplied = true; }
                    break;
            }
        }

        private void OnGridSelectionChanged(object sender, EventArgs e) => UpdateDetail();

        private void OnGridCellMouseDown(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0) return;
            var col = e.ColumnIndex >= 0 ? e.ColumnIndex : 0;
            if (col >= _grid.Columns.Count) col = 0;
            var cell = _grid.Rows[e.RowIndex].Cells[col];
            if (cell.Visible)
                _grid.CurrentCell = cell;
            // 仅当右键命中的行不在当前选中集合内才重置选择；否则保留 Shift/Ctrl 多选，
            // 供菜单的「重新转换」（遍历 SelectedRows）批量处理（多选右键）。
            if (!_grid.Rows[e.RowIndex].Selected)
            {
                _grid.ClearSelection();
                _grid.Rows[e.RowIndex].Selected = true;
            }
        }

        private void OnGridCellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            if (!(_grid.Rows[e.RowIndex].DataBoundItem is ConversionJob job)) return;
            if (CanOpenPdf(job)) TryOpenPdf(job.OutputPath);
        }

        // ——— UI 状态 ———

        private ConversionJob CurrentJob
        {
            get
            {
                if (_grid.CurrentRow == null) return null;
                return _grid.CurrentRow.DataBoundItem as ConversionJob;
            }
        }

        private static bool CanOpenPdf(ConversionJob job)
        {
            if (job == null) return false;
            switch (job.Status)
            {
                case JobStatus.Succeeded:
                case JobStatus.SucceededWithWarnings:
                case JobStatus.Skipped:
                    break;
                default:
                    return false;
            }
            var path = job.OutputPath;
            if (string.IsNullOrEmpty(path)) return false;
            if (!string.Equals(Path.GetExtension(path), ".pdf", StringComparison.OrdinalIgnoreCase)) return false;
            return File.Exists(path);
        }

        private static bool CanOpenFolder(ConversionJob job)
        {
            if (job == null || string.IsNullOrEmpty(job.OutputPath)) return false;
            var parent = Path.GetDirectoryName(job.OutputPath);
            return !string.IsNullOrEmpty(parent) && Directory.Exists(parent);
        }

        private static bool IsTerminal(JobStatus st) =>
            st == JobStatus.Succeeded || st == JobStatus.SucceededWithWarnings || st == JobStatus.Skipped;

        private void UpdateCommands(bool runningHint = false)
        {
            bool running = runningHint || _session.IsRunning;
            bool hasPending = _binding.Any(j => j.Status == JobStatus.Pending);
            bool hasRetryable = _binding.Any(j => j.Status == JobStatus.Failed || j.Status == JobStatus.Cancelled);
            bool flatten = _radFlatten.Checked;
            bool flattenDirSet = !string.IsNullOrWhiteSpace(_txtFlatten.Text);

            _btnAddFiles.Enabled = !running;
            _btnAddFolder.Enabled = !running;
            _btnRemove.Enabled = !running;
            _btnClear.Enabled = !running;
            _radSidecar.Enabled = !running;
            _radFlatten.Enabled = !running;
            _btnBrowse.Enabled = !running;
            _chkSkip.Enabled = !running;
            _txtFlatten.Enabled = !running && flatten;

            _btnStart.Enabled = !running && hasPending && (flatten ? flattenDirSet : true);
            _btnCancel.Enabled = running;
            _btnRetry.Enabled = !running && hasRetryable;

            _gridMenu.Enabled = !running;

            // 列表操作（增/删/清空/重试/重新转换）只走 UpdateCommands，
            // 必须在同一处刷新页脚与进度条，否则结束后仍显示旧批次统计（List ops UI 漂移）。
            UpdateProgress();
            UpdateFooter();
        }

        private void OnJobUpdated(ConversionJob job)
        {
            if (_closing || IsDisposed) return;
            UpdateDetail();
            UpdateProgress();
            UpdateFooter();
            UpdateCommands();
        }

        private void UpdateProgress()
        {
            if (_runIds.Count == 0)
            {
                _progress.Maximum = 1;
                _progress.Value = 0;
                return;
            }
            var terminalIds = _binding
                .Where(j => _runIds.Contains(j.Id) && IsTerminalState(j.Status))
                .Select(j => j.Id)
                .ToHashSet();
            _progress.Maximum = _runIds.Count;
            _progress.Value = _runIds.Count(id => terminalIds.Contains(id));
        }

        private static bool IsTerminalState(JobStatus st) =>
            st == JobStatus.Succeeded || st == JobStatus.SucceededWithWarnings ||
            st == JobStatus.Skipped || st == JobStatus.Failed || st == JobStatus.Cancelled;

        private void UpdateFooter()
        {
            var success = _binding.Count(j => j.Status == JobStatus.Succeeded);
            var warn = _binding.Count(j => j.Status == JobStatus.SucceededWithWarnings);
            var failed = _binding.Count(j => j.Status == JobStatus.Failed);
            var skipped = _binding.Count(j => j.Status == JobStatus.Skipped);
            var pending = _binding.Count(j => j.Status == JobStatus.Pending);
            var cancelled = _binding.Count(j => j.Status == JobStatus.Cancelled);

            var completed = _runIds.Count(id => _binding.Any(j => j.Id == id && IsTerminalState(j.Status)));
            var text = string.Format(
                "{0}/{1}  成功 {2}  成功(警告) {3}  失败 {4}  跳过 {5}",
                completed, _runIds.Count, success, warn, failed, skipped);
            if (pending > 0) text += string.Format("  待处理 {0}", pending);
            if (cancelled > 0) text += string.Format("  已取消 {0}", cancelled);

            // 运行中显示当前文件名
            var running = _binding.FirstOrDefault(j => j.Status == JobStatus.Running);
            if (running != null)
                text += "  ── " + Path.GetFileName(running.SourcePath);

            _lblFooter.Text = text;
        }

        private void UpdateDetail()
        {
            var job = CurrentJob;
            if (job == null)
            {
                _txtError.Text = string.Empty;
                _lblWarnSummary.Text = string.Empty;
                _lblFonts.Text = string.Empty;
                return;
            }

            _txtError.Text = job.ErrorText ?? string.Empty;

            // 警告摘要：MissingResource 162（先按 kind 合计），再 (kind, message) ×n
            if (job.WarningGroups == null || job.WarningGroups.Count == 0)
            {
                _lblWarnSummary.Text = string.Empty;
            }
            else
            {
                var byKind = job.WarningGroups.GroupBy(g => g.Kind ?? string.Empty);
                var lines = new List<string>();
                foreach (var gk in byKind)
                    lines.Add(string.Format("{0}  {1}", gk.Key, gk.Sum(x => x.Count)));
                foreach (var g in job.WarningGroups)
                    lines.Add(string.Format("  {0} × {1}", g.Message, g.Count));
                _lblWarnSummary.Text = string.Join(Environment.NewLine, lines);
            }

            if (_detected.Engine == CliEngine.Standard && job.Fonts != null && job.Fonts.Count > 0)
            {
                _lblFonts.Text = string.Join(", ",
                    job.Fonts.Select(f => f.Name + (f.Missing ? "（缺失）" : "")));
            }
            else
            {
                _lblFonts.Text = string.Empty;
            }
        }

        private async void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (_forceClose) return;
            if (_closing) { e.Cancel = true; return; }
            if (!_session.IsRunning) return;

            var r = MessageBox.Show(this,
                "正在转换。关闭将取消当前文件。若正在覆盖已有 PDF，原文件可能已损坏且无法恢复。确定退出？",
                "OfdPipe.Gui", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (r != DialogResult.Yes) { e.Cancel = true; return; }

            e.Cancel = true;
            this.Enabled = false;
            _closing = true;
            _cts?.Cancel();

            while (_session.IsRunning)
                await Task.Delay(50);

            _forceClose = true;
            Close();
        }
    }
}
