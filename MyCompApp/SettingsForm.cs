using System.Text.Json;

namespace MyCompApp;

public class SettingsForm : Form
{
    private TabControl tabControl;
    private DataGridView dgvModules;
    private DataGridView dgvFtpPaths;
    private ComboBox cboScriptModule;
    private DataGridView dgvScripts;
    private DataGridView dgvHighlight;
    private TextBox txtPromptPattern;
    private Button btnSave;
    private Button btnCancel;
    private AppSettings _settings;

    public SettingsForm(AppSettings settings)
    {
        _settings = settings;
        InitializeUI();
        LoadData();
    }

    private void InitializeUI()
    {
        this.Text = "설정";
        this.Size = new Size(700, 550);
        this.StartPosition = FormStartPosition.CenterParent;
        this.MinimumSize = new Size(600, 450);
        this.FormBorderStyle = FormBorderStyle.Sizable;
        this.MaximizeBox = false;

        tabControl = new TabControl { Dock = DockStyle.Fill };

        // Tab 1: 모듈 목록
        var tabModules = new TabPage("모듈 목록");
        dgvModules = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToResizeRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            Font = new Font("Segoe UI", 9)
        };
        dgvModules.Columns.Add("ModuleName", "모듈명");
        AddDeleteSupport(dgvModules);
        tabModules.Controls.Add(dgvModules);

        // Tab 2: 원격 경로
        var tabPaths = new TabPage("원격 경로");
        dgvFtpPaths = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToResizeRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            Font = new Font("Segoe UI", 9)
        };
        dgvFtpPaths.Columns.Add("Module", "모듈");
        dgvFtpPaths.Columns.Add("RemotePath", "원격 경로");
        AddDeleteSupport(dgvFtpPaths);
        tabPaths.Controls.Add(dgvFtpPaths);

        // Tab 3: 스크립트
        var tabScripts = new TabPage("스크립트");
        var scriptPanel = new Panel { Dock = DockStyle.Fill };

        var scriptTopPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 35,
            WrapContents = false,
            Padding = new Padding(2)
        };
        var lblScriptModule = new Label { Text = "모듈:", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 6, 4, 0) };
        cboScriptModule = new ComboBox { Width = 120, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 4, 8, 0) };
        cboScriptModule.SelectedIndexChanged += CboScriptModule_SelectedIndexChanged;
        var lblPrompt = new Label { Text = "프롬프트:", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 6, 4, 0) };
        txtPromptPattern = new TextBox { Width = 150, Margin = new Padding(0, 4, 8, 0) };
        var lblPromptHelp = new Label { Text = "(콤마 구분, 대기값 없을 때 자동감지)", AutoSize = true, ForeColor = Color.Gray, Margin = new Padding(0, 6, 0, 0) };
        scriptTopPanel.Controls.AddRange(new Control[] { lblScriptModule, cboScriptModule, lblPrompt, txtPromptPattern, lblPromptHelp });

        dgvScripts = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToResizeRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            Font = new Font("Segoe UI", 9)
        };
        dgvScripts.Columns.Add("Input", "입력값");
        dgvScripts.Columns.Add("Wait", "대기값");
        AddDeleteSupport(dgvScripts);

        var scriptBtnPanel = new Panel { Dock = DockStyle.Right, Width = 40 };
        var btnUp = new Button { Text = "▲", Width = 36, Height = 30, Location = new Point(2, 10) };
        var btnDown = new Button { Text = "▼", Width = 36, Height = 30, Location = new Point(2, 45) };
        btnUp.Click += (s, e) => MoveScriptRow(-1);
        btnDown.Click += (s, e) => MoveScriptRow(1);
        scriptBtnPanel.Controls.AddRange(new Control[] { btnUp, btnDown });

        scriptPanel.Controls.Add(dgvScripts);
        scriptPanel.Controls.Add(scriptBtnPanel);
        scriptPanel.Controls.Add(scriptTopPanel);
        tabScripts.Controls.Add(scriptPanel);

        // Tab 4: 구문 강조
        var tabHighlight = new TabPage("구문 강조");
        dgvHighlight = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToResizeRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            Font = new Font("Segoe UI", 9)
        };
        dgvHighlight.Columns.Add("Keyword", "구문");
        var colorCol = new DataGridViewTextBoxColumn { Name = "Color", HeaderText = "글자색" };
        dgvHighlight.Columns.Add(colorCol);
        var bgColorCol = new DataGridViewTextBoxColumn { Name = "BackColor", HeaderText = "배경색" };
        dgvHighlight.Columns.Add(bgColorCol);
        var previewCol = new DataGridViewTextBoxColumn { Name = "Preview", HeaderText = "미리보기", ReadOnly = true };
        dgvHighlight.Columns.Add(previewCol);
        dgvHighlight.CellFormatting += DgvHighlight_CellFormatting;
        dgvHighlight.CellClick += DgvHighlight_CellClick;
        AddDeleteSupport(dgvHighlight);

        var hlHelpPanel = new Panel { Dock = DockStyle.Top, Height = 30 };
        var hlHelp = new Label
        {
            Text = "구문: 강조할 텍스트,  색상: #RRGGBB 형식 (색상 셀 클릭으로 선택 가능)",
            AutoSize = true, ForeColor = Color.Gray, Location = new Point(4, 7)
        };
        hlHelpPanel.Controls.Add(hlHelp);
        tabHighlight.Controls.Add(dgvHighlight);
        tabHighlight.Controls.Add(hlHelpPanel);

        tabControl.TabPages.AddRange(new[] { tabModules, tabPaths, tabScripts, tabHighlight });

        // 하단 버튼
        var bottomPanel = new Panel { Dock = DockStyle.Bottom, Height = 45 };
        btnSave = new Button { Text = "저장", Width = 80, Height = 30, Anchor = AnchorStyles.Right };
        btnCancel = new Button { Text = "취소", Width = 80, Height = 30, Anchor = AnchorStyles.Right };
        btnSave.Click += BtnSave_Click;
        btnCancel.Click += (s, e) => { this.DialogResult = DialogResult.Cancel; this.Close(); };

        bottomPanel.Resize += (s, e) =>
        {
            btnCancel.Location = new Point(bottomPanel.Width - btnCancel.Width - 10, 8);
            btnSave.Location = new Point(btnCancel.Left - btnSave.Width - 8, 8);
        };
        bottomPanel.Controls.AddRange(new Control[] { btnSave, btnCancel });

        this.Controls.Add(tabControl);
        this.Controls.Add(bottomPanel);
    }

    private void LoadData()
    {
        // 모듈 목록
        foreach (var mod in _settings.Modules)
            dgvModules.Rows.Add(mod);

        // 원격 경로
        foreach (var kv in _settings.FtpPaths)
            dgvFtpPaths.Rows.Add(kv.Key, kv.Value);

        // 프롬프트 패턴
        txtPromptPattern.Text = _settings.PromptPattern;

        // 스크립트 모듈 콤보
        foreach (var mod in _settings.Modules)
            cboScriptModule.Items.Add(mod);
        if (cboScriptModule.Items.Count > 0)
            cboScriptModule.SelectedIndex = 0;

        // 구문 강조
        foreach (var rule in _settings.HighlightRules)
            dgvHighlight.Rows.Add(rule.Keyword, rule.Color, rule.BackColor, "Sample");
    }

    private void CboScriptModule_SelectedIndexChanged(object? sender, EventArgs e)
    {
        // 현재 선택된 모듈의 스크립트를 이전 모듈에 저장
        SaveCurrentScriptsToBuffer();

        // 새 모듈의 스크립트 로드
        dgvScripts.Rows.Clear();
        var module = cboScriptModule.SelectedItem?.ToString();
        if (module == null) return;

        if (_settings.Scripts.TryGetValue(module, out var steps))
        {
            foreach (var step in steps)
                dgvScripts.Rows.Add(step.Input, step.Wait);
        }
    }

    private string? _lastScriptModule;

    private void SaveCurrentScriptsToBuffer()
    {
        if (_lastScriptModule == null)
        {
            _lastScriptModule = cboScriptModule.SelectedItem?.ToString();
            return;
        }

        var steps = new List<ScriptStep>();
        foreach (DataGridViewRow row in dgvScripts.Rows)
        {
            if (row.IsNewRow) continue;
            steps.Add(new ScriptStep
            {
                Input = row.Cells["Input"].Value?.ToString() ?? "",
                Wait = row.Cells["Wait"].Value?.ToString() ?? ""
            });
        }
        _settings.Scripts[_lastScriptModule] = steps;
        _lastScriptModule = cboScriptModule.SelectedItem?.ToString();
    }

    private void AddDeleteSupport(DataGridView dgv)
    {
        // Delete 키로 선택 행 삭제
        dgv.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Delete && dgv.SelectedRows.Count > 0)
            {
                foreach (DataGridViewRow row in dgv.SelectedRows)
                {
                    if (!row.IsNewRow)
                        dgv.Rows.Remove(row);
                }
                e.Handled = true;
            }
        };

        // 우클릭 컨텍스트 메뉴
        var contextMenu = new ContextMenuStrip();
        var menuDelete = new ToolStripMenuItem("행 삭제");
        menuDelete.Click += (s, e) =>
        {
            if (dgv.SelectedRows.Count > 0)
            {
                foreach (DataGridViewRow row in dgv.SelectedRows)
                {
                    if (!row.IsNewRow)
                        dgv.Rows.Remove(row);
                }
            }
        };
        contextMenu.Items.Add(menuDelete);
        dgv.ContextMenuStrip = contextMenu;

        // 우클릭 시 해당 행 선택
        dgv.CellMouseDown += (s, e) =>
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
            {
                dgv.ClearSelection();
                dgv.Rows[e.RowIndex].Selected = true;
            }
        };
    }

    private void MoveScriptRow(int direction)
    {
        if (dgvScripts.SelectedRows.Count == 0) return;
        int idx = dgvScripts.SelectedRows[0].Index;
        int newIdx = idx + direction;
        if (newIdx < 0 || newIdx >= dgvScripts.Rows.Count) return;
        if (dgvScripts.Rows[idx].IsNewRow || dgvScripts.Rows[newIdx].IsNewRow) return;

        var inputVal = dgvScripts.Rows[idx].Cells["Input"].Value;
        var waitVal = dgvScripts.Rows[idx].Cells["Wait"].Value;

        dgvScripts.Rows[idx].Cells["Input"].Value = dgvScripts.Rows[newIdx].Cells["Input"].Value;
        dgvScripts.Rows[idx].Cells["Wait"].Value = dgvScripts.Rows[newIdx].Cells["Wait"].Value;

        dgvScripts.Rows[newIdx].Cells["Input"].Value = inputVal;
        dgvScripts.Rows[newIdx].Cells["Wait"].Value = waitVal;

        dgvScripts.ClearSelection();
        dgvScripts.Rows[newIdx].Selected = true;
    }

    private void DgvHighlight_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || dgvHighlight.Rows[e.RowIndex].IsNewRow) return;
        if (dgvHighlight.Columns[e.ColumnIndex].Name != "Preview") return;

        var row = dgvHighlight.Rows[e.RowIndex];
        var colorStr = row.Cells["Color"].Value?.ToString();
        var bgColorStr = row.Cells["BackColor"].Value?.ToString();
        try
        {
            e.CellStyle!.ForeColor = !string.IsNullOrEmpty(colorStr)
                ? ColorTranslator.FromHtml(colorStr) : Color.LightGreen;
            e.CellStyle.BackColor = !string.IsNullOrEmpty(bgColorStr)
                ? ColorTranslator.FromHtml(bgColorStr) : Color.FromArgb(30, 30, 30);
            e.CellStyle.Font = new Font("Consolas", 10, FontStyle.Bold);
            var keyword = row.Cells["Keyword"].Value?.ToString();
            e.Value = string.IsNullOrEmpty(keyword) ? "Sample" : keyword;
        }
        catch { }
    }

    private void DgvHighlight_CellClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
        var colName = dgvHighlight.Columns[e.ColumnIndex].Name;
        if (colName != "Color" && colName != "BackColor") return;

        var currentVal = dgvHighlight.Rows[e.RowIndex].Cells[colName].Value?.ToString();
        using var dlg = new ColorDialog();
        if (!string.IsNullOrEmpty(currentVal))
        {
            try { dlg.Color = ColorTranslator.FromHtml(currentVal); } catch { }
        }
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            dgvHighlight.Rows[e.RowIndex].Cells[colName].Value =
                $"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}";
            dgvHighlight.InvalidateRow(e.RowIndex);
        }
    }

    private void BtnSave_Click(object? sender, EventArgs e)
    {
        // 모듈 목록 저장
        var modules = new List<string>();
        foreach (DataGridViewRow row in dgvModules.Rows)
        {
            if (row.IsNewRow) continue;
            var val = row.Cells["ModuleName"].Value?.ToString()?.Trim();
            if (!string.IsNullOrEmpty(val))
                modules.Add(val);
        }
        _settings.Modules = modules;

        // 원격 경로 저장
        var paths = new Dictionary<string, string>();
        foreach (DataGridViewRow row in dgvFtpPaths.Rows)
        {
            if (row.IsNewRow) continue;
            var mod = row.Cells["Module"].Value?.ToString()?.Trim();
            var path = row.Cells["RemotePath"].Value?.ToString()?.Trim();
            if (!string.IsNullOrEmpty(mod) && !string.IsNullOrEmpty(path))
                paths[mod] = path;
        }
        _settings.FtpPaths = paths;

        // 현재 편집 중인 스크립트 저장
        var currentModule = cboScriptModule.SelectedItem?.ToString();
        if (!string.IsNullOrEmpty(currentModule))
        {
            var steps = new List<ScriptStep>();
            foreach (DataGridViewRow row in dgvScripts.Rows)
            {
                if (row.IsNewRow) continue;
                steps.Add(new ScriptStep
                {
                    Input = row.Cells["Input"].Value?.ToString() ?? "",
                    Wait = row.Cells["Wait"].Value?.ToString() ?? ""
                });
            }
            _settings.Scripts[currentModule] = steps;
        }

        // 구문 강조 저장
        var hlRules = new List<HighlightRule>();
        foreach (DataGridViewRow row in dgvHighlight.Rows)
        {
            if (row.IsNewRow) continue;
            var keyword = row.Cells["Keyword"].Value?.ToString()?.Trim();
            var color = row.Cells["Color"].Value?.ToString()?.Trim();
            var bgColor = row.Cells["BackColor"].Value?.ToString()?.Trim() ?? "";
            if (!string.IsNullOrEmpty(keyword) && !string.IsNullOrEmpty(color))
                hlRules.Add(new HighlightRule { Keyword = keyword, Color = color, BackColor = bgColor });
        }
        _settings.HighlightRules = hlRules;

        // 프롬프트 패턴 저장
        _settings.PromptPattern = txtPromptPattern.Text.Trim();

        _settings.Save();
        this.DialogResult = DialogResult.OK;
        this.Close();
    }
}
