using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Renci.SshNet;

namespace MyCompApp;

internal static class ShellIcon
{
    private const uint SHGFI_ICON = 0x100;
    private const uint SHGFI_SMALLICON = 0x1;
    private const uint SHGFI_OPENICON = 0x2;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes,
        ref SHFILEINFO psfi, uint cbSizeFileInfo, uint uFlags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public static Icon? GetIcon(string path, bool small = true, bool open = false)
    {
        var shfi = new SHFILEINFO();
        uint flags = SHGFI_ICON | (small ? SHGFI_SMALLICON : 0);
        if (open) flags |= SHGFI_OPENICON;
        SHGetFileInfo(path, 0, ref shfi, (uint)Marshal.SizeOf(shfi), flags);
        if (shfi.hIcon == IntPtr.Zero) return null;
        var icon = (Icon)Icon.FromHandle(shfi.hIcon).Clone();
        DestroyIcon(shfi.hIcon);
        return icon;
    }
}

public partial class Form1 : Form
{
    // Toolbar controls
    private Panel toolbarPanel;
    private TextBox txtPath;
    private ComboBox cboModule;
    private TextBox txtServerIP;
    private ComboBox cboProtocol;
    private TextBox txtPort;
    private TextBox txtUserID;
    private TextBox txtPassword;
    private Label lblModule;
    private Label lblServerIP;
    private Label lblProtocol;
    private Label lblPort;
    private Label lblUserID;
    private Label lblPassword;
    private Label lblFtpMode;
    private ComboBox cboFtpMode;

    // Main layout
    private SplitContainer splitMain;       // A(top) / B(bottom)
    private SplitContainer splitTop;        // AA(left) / AB(right)
    private SplitContainer splitLeft;       // AAA(folder tree) / AAB(file list)

    // Content controls
    private TreeView treeFolder;            // AAA - folder tree
    private ListView listFiles;             // AAB - file list
    private RichTextBox txtTelnetOutput;    // AB  - telnet/ssh output
    private RichTextBox txtLog;             // B   - log output

    private Panel highlightMarkerPanel;           // 강조 위치 마커 패널
    private List<(float Ratio, Color Color)> _highlightMarkers = new();

    private int _sortColumn = -1;
    private SortOrder _sortOrder = SortOrder.None;
    private AppSettings _settings;

    public Form1()
    {
        _settings = AppSettings.Load();
        InitializeUI();
        this.Load += (s, e) => LoadSettings();
        this.FormClosing += (s, e) => SaveSettings();
    }

    private void InitializeUI()
    {
        this.Text = "MyComp";
        this.WindowState = FormWindowState.Maximized;
        this.MinimumSize = new Size(800, 600);
        var icoStream = GetType().Assembly.GetManifestResourceStream("MyCompApp.app.ico");
        if (icoStream != null) this.Icon = new Icon(icoStream);

        BuildMainLayout();
        BuildToolbar();
        BuildMenu();

        // Wire up events
        treeFolder.BeforeExpand += TreeFolder_BeforeExpand;
        treeFolder.AfterSelect += TreeFolder_AfterSelect;
        listFiles.DoubleClick += ListFiles_DoubleClick;

        // Load drives into tree
        LoadDrives();
    }

    private void BuildMenu()
    {
        var menuStrip = new MenuStrip();

        // 파일 메뉴
        var menuFile = new ToolStripMenuItem("파일(&F)");
        var menuSettings = new ToolStripMenuItem("설정(&S)");
        menuSettings.Click += (s, e) =>
        {
            using var form = new SettingsForm(_settings);
            if (form.ShowDialog(this) == DialogResult.OK)
            {
                var selectedModule = cboModule.SelectedItem?.ToString();
                cboModule.Items.Clear();
                foreach (var mod in _settings.Modules)
                    cboModule.Items.Add(mod);
                if (!string.IsNullOrEmpty(selectedModule) && cboModule.Items.Contains(selectedModule))
                    cboModule.SelectedItem = selectedModule;
                else if (cboModule.Items.Count > 0)
                    cboModule.SelectedIndex = 0;

                AppendLog("[INFO] 설정이 저장되었습니다.");
            }
        };
        var menuExit = new ToolStripMenuItem("종료(&X)");
        menuExit.Click += (s, e) => this.Close();

        menuFile.DropDownItems.Add(menuSettings);
        menuFile.DropDownItems.Add(new ToolStripSeparator());
        menuFile.DropDownItems.Add(menuExit);

        menuStrip.Items.Add(menuFile);
        this.MainMenuStrip = menuStrip;
        this.Controls.Add(menuStrip);
    }

    private void BuildToolbar()
    {
        toolbarPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 40,
            BackColor = SystemColors.Control
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(4, 6, 4, 6)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        // Left panel: Path
        var leftPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoSize = false };
        var lblPath = new Label { Text = "Path:", AutoSize = true, Anchor = AnchorStyles.Left, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 4, 4, 0) };
        txtPath = new TextBox { Width = 400, ReadOnly = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 2, 0, 0) };
        leftPanel.Controls.AddRange(new Control[] { lblPath, txtPath });
        leftPanel.Resize += (s, e) =>
        {
            txtPath.Width = leftPanel.Width - lblPath.Width - 12;
        };

        // Right panel: 모듈, 프로토콜, 서버IP, 포트, 사용자, 비번
        var rightPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoSize = true };
        lblModule = new Label { Text = "모듈:", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 4, 2, 0) };
        cboModule = new ComboBox { Width = 100, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 2, 8, 0) };
        foreach (var mod in _settings.Modules)
            cboModule.Items.Add(mod);
        if (cboModule.Items.Count > 0)
            cboModule.SelectedIndex = 0;
        lblProtocol = new Label { Text = "프로토콜:", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 4, 2, 0) };
        cboProtocol = new ComboBox { Width = 80, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 2, 8, 0) };
        cboProtocol.Items.AddRange(new object[] { "SSH", "TELNET" });
        cboProtocol.SelectedIndex = 0;
        lblServerIP = new Label { Text = "서버IP:", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 4, 2, 0) };
        txtServerIP = new TextBox { Width = 110, Margin = new Padding(0, 2, 8, 0) };
        lblPort = new Label { Text = "포트:", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 4, 2, 0) };
        txtPort = new TextBox { Width = 90, Margin = new Padding(0, 2, 8, 0), Text = "22" };
        lblUserID = new Label { Text = "사용자:", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 4, 2, 0) };
        txtUserID = new TextBox { Width = 70, Margin = new Padding(0, 2, 8, 0) };
        lblPassword = new Label { Text = "비번:", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 4, 2, 0) };
        txtPassword = new TextBox { Width = 70, UseSystemPasswordChar = true, Margin = new Padding(0, 2, 8, 0) };
        lblFtpMode = new Label { Text = "FTP:", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 4, 2, 0) };
        cboFtpMode = new ComboBox { Width = 75, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 2, 0, 0) };
        cboFtpMode.Items.AddRange(new object[] { "Passive", "Active" });
        cboFtpMode.SelectedIndex = 0;
        rightPanel.Controls.AddRange(new Control[] { lblModule, cboModule, lblProtocol, cboProtocol, lblServerIP, txtServerIP, lblPort, txtPort, lblUserID, txtUserID, lblPassword, txtPassword, lblFtpMode, cboFtpMode });
        // 프로토콜 변경 시 기본 포트 변경
        cboProtocol.SelectedIndexChanged += (s, ev) =>
        {
            if (cboProtocol.SelectedItem?.ToString() == "SSH" && txtPort.Text == "23")
                txtPort.Text = "22";
            else if (cboProtocol.SelectedItem?.ToString() == "TELNET" && txtPort.Text == "22")
                txtPort.Text = "23";
        };

        layout.Controls.Add(leftPanel, 0, 0);
        layout.Controls.Add(rightPanel, 1, 0);

        toolbarPanel.Controls.Add(layout);
        this.Controls.Add(toolbarPanel);
    }

    private void BuildMainLayout()
    {
        // Main split: top(A) 70% / bottom(B) 30%
        splitMain = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 500,
            SplitterWidth = 5
        };

        // Top split: left(AA) / right(AB)
        splitTop = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterWidth = 5
        };

        // Left split: folder tree(AAA) / file list(AAB)
        splitLeft = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterWidth = 5
        };

        // AAA - Folder tree
        var treeImageList = new ImageList { ImageSize = new Size(16, 16), ColorDepth = ColorDepth.Depth32Bit };
        treeFolder = new TreeView
        {
            Dock = DockStyle.Fill,
            ShowLines = true,
            ShowPlusMinus = true,
            ShowRootLines = true,
            HideSelection = false,
            Font = new Font("Segoe UI", 9),
            ImageList = treeImageList,
            ItemHeight = 22
        };
        splitLeft.Panel1.Controls.Add(treeFolder);

        // AAB - File list with toolbar
        var filePanel = new Panel { Dock = DockStyle.Fill };

        var fileToolbar = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden };
        var btnRefresh = new ToolStripButton("새로고침") { DisplayStyle = ToolStripItemDisplayStyle.Text };
        btnRefresh.Click += (s, e) =>
        {
            var path = txtPath.Text;
            if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
                LoadFiles(path);
        };
        fileToolbar.Items.Add(btnRefresh);

        var fileImageList = new ImageList { ImageSize = new Size(16, 16), ColorDepth = ColorDepth.Depth32Bit };
        listFiles = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            Font = new Font("Segoe UI", 9),
            SmallImageList = fileImageList
        };
        listFiles.Columns.Add("파일명", 200, HorizontalAlignment.Center);
        listFiles.Columns.Add("크기", 100, HorizontalAlignment.Right);
        listFiles.Columns.Add("수정일", 150, HorizontalAlignment.Center);
        listFiles.ColumnClick += ListFiles_ColumnClick;

        filePanel.Controls.Add(listFiles);
        filePanel.Controls.Add(fileToolbar);
        splitLeft.Panel2.Controls.Add(filePanel);

        splitTop.Panel1.Controls.Add(splitLeft);

        // AB - SSH/Telnet output
        txtTelnetOutput = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BackColor = Color.Black,
            ForeColor = Color.LightGreen,
            Font = new Font("Consolas", 10),
            WordWrap = false
        };

        // 강조 위치 마커 패널 (스크롤바 옆)
        highlightMarkerPanel = new Panel
        {
            Dock = DockStyle.Right,
            Width = 14,
            BackColor = Color.FromArgb(30, 30, 30),
            Cursor = Cursors.Hand
        };
        highlightMarkerPanel.Paint += HighlightMarkerPanel_Paint;
        highlightMarkerPanel.MouseClick += HighlightMarkerPanel_MouseClick;

        splitTop.Panel2.Controls.Add(txtTelnetOutput);
        splitTop.Panel2.Controls.Add(highlightMarkerPanel);

        splitMain.Panel1.Controls.Add(splitTop);

        // B - Log output
        txtLog = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BackColor = Color.FromArgb(30, 30, 30),
            ForeColor = Color.White,
            Font = new Font("Consolas", 9),
            WordWrap = false
        };
        splitMain.Panel2.Controls.Add(txtLog);

        this.Controls.Add(splitMain);
        splitMain.BringToFront();

        // Set splitter ratios after layout
        this.Load += (s, e) =>
        {
            splitMain.SplitterDistance = (int)(splitMain.Height * 0.7);
            splitTop.SplitterDistance = (int)(splitTop.Width * 0.5);
            splitLeft.SplitterDistance = (int)(splitLeft.Width * 0.5);
        };
    }

    /// <summary>
    /// 포트 문자열 파싱: "8022" -> (8022, 8022), "8022, 8021" -> (8022, 8021)
    /// 첫 번째 = 파일전송(SFTP/FTP) 포트, 두 번째 = 터미널(SSH/TELNET) 포트
    /// </summary>
    private (int transferPort, int terminalPort) ParsePorts(string portText, string protocol)
    {
        var defaultPort = protocol == "SSH" ? 22 : 23;
        var parts = portText.Split(',').Select(p => p.Trim()).ToArray();
        if (parts.Length >= 2)
        {
            var p1 = int.TryParse(parts[0], out var v1) ? v1 : defaultPort;
            var p2 = int.TryParse(parts[1], out var v2) ? v2 : defaultPort;
            return (p1, p2);
        }
        else
        {
            var p = int.TryParse(parts[0], out var v) ? v : defaultPort;
            return (p, p);
        }
    }

    private int GetOrAddIcon(string path, bool open = false)
    {
        var key = path + (open ? "|open" : "");
        var imgList = treeFolder.ImageList!;
        if (imgList.Images.ContainsKey(key))
            return imgList.Images.IndexOfKey(key);
        var icon = ShellIcon.GetIcon(path, small: true, open: open);
        if (icon != null)
        {
            imgList.Images.Add(key, icon);
            return imgList.Images.Count - 1;
        }
        return 0;
    }

    private void LoadDrives()
    {
        treeFolder.Nodes.Clear();
        treeFolder.ImageList!.Images.Clear();

        // 내 컴퓨터 아이콘
        var myPcIcon = ShellIcon.GetIcon(Environment.GetFolderPath(Environment.SpecialFolder.MyComputer));
        if (myPcIcon != null) treeFolder.ImageList.Images.Add("mypc", myPcIcon);

        var rootNode = new TreeNode("내 컴퓨터")
        {
            Tag = "ROOT",
            ImageKey = "mypc",
            SelectedImageKey = "mypc"
        };

        foreach (var drive in DriveInfo.GetDrives())
        {
            var label = drive.IsReady
                ? $"{drive.VolumeLabel} ({drive.Name.TrimEnd('\\')})"
                : $"{drive.DriveType} ({drive.Name.TrimEnd('\\')})";
            var idx = GetOrAddIcon(drive.Name);
            var node = new TreeNode(label)
            {
                Tag = drive.Name,
                ImageIndex = idx,
                SelectedImageIndex = idx
            };
            if (drive.IsReady)
                node.Nodes.Add(""); // dummy for expand
            rootNode.Nodes.Add(node);
        }

        treeFolder.Nodes.Add(rootNode);
        rootNode.Expand();
    }

    private void TreeFolder_BeforeExpand(object? sender, TreeViewCancelEventArgs e)
    {
        var node = e.Node;
        if (node == null) return;

        var tag = node.Tag?.ToString();
        if (tag == "ROOT") return;

        node.Nodes.Clear();
        if (string.IsNullOrEmpty(tag)) return;

        try
        {
            foreach (var dir in Directory.GetDirectories(tag))
            {
                var dirName = Path.GetFileName(dir);
                var idx = GetOrAddIcon(dir);
                var openIdx = GetOrAddIcon(dir, open: true);
                var child = new TreeNode(dirName)
                {
                    Tag = dir,
                    ImageIndex = idx,
                    SelectedImageIndex = openIdx
                };
                child.Nodes.Add(""); // dummy for expand
                node.Nodes.Add(child);
            }
        }
        catch (UnauthorizedAccessException)
        {
            AppendLog($"[WARN] Access denied: {tag}");
        }
        catch (Exception ex)
        {
            AppendLog($"[ERROR] {ex.Message}");
        }
    }

    private void TreeFolder_AfterSelect(object? sender, TreeViewEventArgs e)
    {
        var path = e.Node?.Tag?.ToString();
        if (string.IsNullOrEmpty(path) || path == "ROOT") return;

        txtPath.Text = path;
        LoadFiles(path);
    }

    private int GetOrAddFileIcon(string filePath)
    {
        var ext = Path.GetExtension(filePath).ToLowerInvariant();
        if (string.IsNullOrEmpty(ext)) ext = ".file";
        var imgList = listFiles.SmallImageList!;
        if (imgList.Images.ContainsKey(ext))
            return imgList.Images.IndexOfKey(ext);
        var icon = ShellIcon.GetIcon(filePath);
        if (icon != null)
        {
            imgList.Images.Add(ext, icon);
            return imgList.Images.Count - 1;
        }
        return 0;
    }

    private void LoadFiles(string dirPath)
    {
        listFiles.Items.Clear();
        listFiles.SmallImageList!.Images.Clear();
        try
        {
            foreach (var file in Directory.GetFiles(dirPath))
            {
                var fi = new FileInfo(file);
                var iconIdx = GetOrAddFileIcon(fi.FullName);
                var item = new ListViewItem(fi.Name, iconIdx);
                var sizeItem = item.SubItems.Add(fi.Length.ToString("N0"));
                sizeItem.Tag = fi.Length;
                var dateItem = item.SubItems.Add(fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss"));
                dateItem.Tag = fi.LastWriteTime;
                item.Tag = fi.FullName;
                listFiles.Items.Add(item);
            }
        }
        catch (UnauthorizedAccessException)
        {
            AppendLog($"[WARN] Access denied: {dirPath}");
        }
        catch (Exception ex)
        {
            AppendLog($"[ERROR] {ex.Message}");
        }

        _sortColumn = 2;
        _sortOrder = SortOrder.Descending;
        listFiles.ListViewItemSorter = new ListViewItemComparer(_sortColumn, _sortOrder);
        listFiles.Sort();
    }

    private void ListFiles_DoubleClick(object? sender, EventArgs e)
    {
        if (listFiles.SelectedItems.Count == 0) return;
        var filePath = listFiles.SelectedItems[0].Tag?.ToString();
        if (string.IsNullOrEmpty(filePath)) return;

        var server = txtServerIP.Text.Trim();
        var userId = txtUserID.Text.Trim();
        var password = txtPassword.Text;
        var module = cboModule.SelectedItem?.ToString() ?? "";
        var protocol = cboProtocol.SelectedItem?.ToString() ?? "SSH";
        var (transferPort, terminalPort) = ParsePorts(txtPort.Text, protocol);

        if (string.IsNullOrEmpty(server))
        {
            AppendLog("[ERROR] 서버IP가 입력되지 않았습니다.");
            return;
        }
        if (string.IsNullOrEmpty(userId))
        {
            AppendLog("[ERROR] 사용자가 입력되지 않았습니다.");
            return;
        }

        if (!_settings.FtpPaths.TryGetValue(module, out var remotePath))
        {
            AppendLog($"[ERROR] 모듈 '{module}'에 대한 원격 경로가 설정되지 않았습니다.");
            return;
        }

        var fileName = System.IO.Path.GetFileName(filePath);

        // 모듈과 파일명 시작 문자 비교
        if (!fileName.StartsWith(module, StringComparison.OrdinalIgnoreCase))
        {
            AppendLogWarning("다른 모듈로 파일이 전송되었습니다.");
        }

        // 출력창 초기화
        txtTelnetOutput.Invoke(new MethodInvoker(() => { txtTelnetOutput.Clear(); _highlightMarkers.Clear(); highlightMarkerPanel.Invalidate(); }));

        // 파일 전송 후 스크립트 실행
        Task.Run(() =>
        {
            bool uploaded;
            if (protocol == "SSH")
            {
                AppendLog($"[SFTP] 전송 시작: {fileName} -> {server}:{transferPort}{remotePath}");
                uploaded = UploadViaSftp(filePath, fileName, server, transferPort, userId, password, remotePath);
            }
            else
            {
                AppendLog($"[FTP] 전송 시작: {fileName} -> {server}:{transferPort}{remotePath}");
                uploaded = UploadViaFtp(filePath, fileName, server, transferPort, userId, password, remotePath);
            }

            if (!uploaded) return;

            // 전송 완료 후 스크립트 실행
            if (!_settings.Scripts.TryGetValue(module, out var steps) || steps.Count == 0)
            {
                AppendLog($"[INFO] 모듈 '{module}'에 대한 스크립트가 설정되지 않았습니다.");
                return;
            }

            // 변수 치환 적용
            var resolvedSteps = ResolveScriptVariables(steps, fileName, module);

            if (protocol == "SSH")
            {
                RunSshScript(server, terminalPort, userId, password, resolvedSteps);
            }
            else
            {
                RunTelnetScript(server, terminalPort, userId, password, resolvedSteps);
            }
        });
    }

    private List<ScriptStep> ResolveScriptVariables(List<ScriptStep> steps, string fileName, string module)
    {
        var nameOnly = System.IO.Path.GetFileNameWithoutExtension(fileName);
        var ext = System.IO.Path.GetExtension(fileName).TrimStart('.');

        return steps.Select(step => new ScriptStep
        {
            Input = step.Input
                .Replace("{FILE_NAME}", fileName)
                .Replace("{FILE}", nameOnly)
                .Replace("{EXT}", ext)
                .Replace("{MODULE}", module),
            Wait = step.Wait
        }).ToList();
    }

    private bool UploadViaSftp(string localPath, string fileName, string server, int port, string userId, string password, string remotePath)
    {
        try
        {
            using var client = new SftpClient(server, port, userId, password);
            client.Connect();
            AppendLog($"[SFTP] 서버 연결 성공: {server}:{port}");

            var remoteFilePath = remotePath.TrimEnd('/') + "/" + fileName;
            using var fileStream = File.OpenRead(localPath);
            client.UploadFile(fileStream, remoteFilePath, true);

            AppendLog($"[SFTP] 전송 완료: {fileName} -> {remoteFilePath}");
            client.Disconnect();
            return true;
        }
        catch (Exception ex)
        {
            AppendLog($"[SFTP] 전송 실패: {fileName} - {ex.Message}");
            return false;
        }
    }

    private bool UploadViaFtp(string localPath, string fileName, string server, int port, string userId, string password, string remotePath)
    {
        try
        {
            var remoteFilePath = remotePath.TrimEnd('/') + "/" + fileName;
            AppendLog($"[FTP] 전송 시작: {fileName} -> {server}:{port}{remoteFilePath}");

            using var client = new FluentFTP.FtpClient(server, userId, password, port);
            client.Config.EncryptionMode = FluentFTP.FtpEncryptionMode.None;
            var ftpMode = (string?)cboFtpMode.Invoke(new Func<string?>(() => cboFtpMode.SelectedItem?.ToString())) ?? "Passive";
            client.Config.DataConnectionType = ftpMode == "Active"
                ? FluentFTP.FtpDataConnectionType.AutoActive
                : FluentFTP.FtpDataConnectionType.PASV;
            client.Connect();

            var status = client.UploadFile(localPath, remoteFilePath, FluentFTP.FtpRemoteExists.Overwrite, true);

            if (status == FluentFTP.FtpStatus.Success)
            {
                AppendLog($"[FTP] 전송 완료: {fileName}");
                return true;
            }
            else
            {
                AppendLog($"[FTP] 전송 실패: {fileName} (Status: {status})");
                return false;
            }
        }
        catch (Exception ex)
        {
            AppendLog($"[FTP] 전송 실패: {fileName} - {ex.Message}");
            return false;
        }
    }

    private void RunSshScript(string server, int port, string userId, string password, List<ScriptStep> steps)
    {
        try
        {
            using var client = new SshClient(server, port, userId, password);
            client.Connect();
            AppendLog($"[SSH] 연결 성공: {server}:{port}");
            AppendTelnetOutput($"--- SSH 연결: {server}:{port} ---\r\n");

            using var shell = client.CreateShellStream("xterm", 120, 40, 800, 600, 4096);
            var timeout = TimeSpan.FromSeconds(30);

            var needsWait = true; // 첫 스텝은 초기 프롬프트 대기 필요
            foreach (var step in steps)
            {
                if (needsWait)
                {
                    var output = WaitForSsh(shell, step.Wait, timeout);
                    AppendTelnetOutput(output);
                }

                if (!string.IsNullOrEmpty(step.Input))
                {
                    shell.WriteLine(step.Input);
                    AppendLog($"[SSH] 명령 전송: {step.Input}");
                    needsWait = true; // 명령을 보냈으니 다음 스텝에서 응답 대기
                }
                else
                {
                    needsWait = false; // 명령을 안 보냈으니 다음 스텝에서 대기 불필요
                }
            }

            // 마지막 출력 수집
            Thread.Sleep(500);
            if (shell.DataAvailable)
            {
                var remaining = shell.Read();
                AppendTelnetOutput(remaining);
            }

            client.Disconnect();
            AppendLog("[SSH] 스크립트 실행 완료");
            AppendTelnetOutput("\r\n--- SSH 연결 종료 ---\r\n");
        }
        catch (Exception ex)
        {
            AppendLog($"[SSH] 오류: {ex.Message}");
        }
    }

    private string[] GetPromptPatterns()
    {
        return _settings.PromptPattern
            .Split(',')
            .Select(pattern => pattern.Trim())
            .Where(pattern => pattern.Length > 0)
            .ToArray();
    }

    private bool EndsWithPrompt(string text)
    {
        var cleaned = StripAnsi(text).TrimEnd();
        if (string.IsNullOrEmpty(cleaned)) return false;
        foreach (var pattern in GetPromptPatterns())
        {
            if (cleaned.EndsWith(pattern))
                return true;
        }
        return false;
    }

    private string WaitForSsh(ShellStream shell, string waitText, TimeSpan timeout)
    {
        var sb = new StringBuilder();
        var deadline = DateTime.Now + timeout;
        var idleMs = 0;
        const int idleThreshold = 500;

        while (DateTime.Now < deadline)
        {
            if (shell.DataAvailable)
            {
                var chunk = shell.Read();
                sb.Append(chunk);
                idleMs = 0;

                var stripped = StripAnsi(sb.ToString());

                // 대기값이 지정된 경우 해당 문자열 감지 (ANSI 제거 후 비교)
                if (!string.IsNullOrEmpty(waitText) && stripped.Contains(waitText))
                    return sb.ToString();

                // 프롬프트 패턴 감지 (데이터 수신 직후에도 체크)
                if (EndsWithPrompt(sb.ToString()))
                    return sb.ToString();
            }
            else
            {
                Thread.Sleep(100);
                idleMs += 100;

                // idle + 프롬프트 패턴 감지
                if (sb.Length > 0 && idleMs >= idleThreshold)
                {
                    if (EndsWithPrompt(sb.ToString()))
                        return sb.ToString();
                }
            }
        }

        if (!string.IsNullOrEmpty(waitText))
            AppendLog($"[SSH] 대기 시간 초과: '{waitText}'");
        return sb.ToString();
    }

    private void RunTelnetScript(string server, int port, string userId, string password, List<ScriptStep> steps)
    {
        try
        {
            using var tcp = new TcpClient();
            tcp.Connect(server, port);
            AppendLog($"[TELNET] 연결 성공: {server}:{port}");
            AppendTelnetOutput($"--- TELNET 연결: {server}:{port} ---\r\n");

            using var stream = tcp.GetStream();
            stream.ReadTimeout = 30000;
            var timeout = TimeSpan.FromSeconds(30);

            // 로그인 처리: login 프롬프트 대기 후 사용자/비번 전송
            var loginOutput = WaitForTelnet(stream, "login:", timeout);
            AppendTelnetOutput(loginOutput);
            SendTelnet(stream, userId);

            var pwOutput = WaitForTelnet(stream, "Password:", timeout);
            AppendTelnetOutput(pwOutput);
            SendTelnet(stream, password);

            // 스크립트 실행
            var needsWait = true; // 첫 스텝은 로그인 후 프롬프트 대기 필요
            foreach (var step in steps)
            {
                if (needsWait)
                {
                    var output = WaitForTelnet(stream, step.Wait, timeout);
                    AppendTelnetOutput(output);
                }

                if (!string.IsNullOrEmpty(step.Input))
                {
                    SendTelnet(stream, step.Input);
                    AppendLog($"[TELNET] 명령 전송: {step.Input}");
                    needsWait = true;
                }
                else
                {
                    needsWait = false;
                }
            }

            // 마지막 출력 수집
            Thread.Sleep(500);
            if (stream.DataAvailable)
            {
                var buf = new byte[4096];
                var n = stream.Read(buf, 0, buf.Length);
                AppendTelnetOutput(Encoding.ASCII.GetString(buf, 0, n));
            }

            AppendLog("[TELNET] 스크립트 실행 완료");
            AppendTelnetOutput("\r\n--- TELNET 연결 종료 ---\r\n");
        }
        catch (Exception ex)
        {
            AppendLog($"[TELNET] 오류: {ex.Message}");
        }
    }

    private string WaitForTelnet(NetworkStream stream, string waitText, TimeSpan timeout)
    {
        var sb = new StringBuilder();
        var deadline = DateTime.Now + timeout;
        var buf = new byte[4096];
        var idleMs = 0;
        const int idleThreshold = 500;

        while (DateTime.Now < deadline)
        {
            if (stream.DataAvailable)
            {
                idleMs = 0;
                var n = stream.Read(buf, 0, buf.Length);

                // IAC 명령 처리 후 순수 텍스트만 추출
                var textBytes = ProcessTelnetIAC(buf, n, stream);
                if (textBytes.Length > 0)
                {
                    var chunk = Encoding.ASCII.GetString(textBytes);
                    sb.Append(chunk);
                }

                var stripped = StripAnsi(sb.ToString());

                // 대기값이 지정된 경우 해당 문자열 감지 (ANSI 제거 후 비교)
                if (!string.IsNullOrEmpty(waitText) && stripped.Contains(waitText))
                    return sb.ToString();

                // 프롬프트 패턴 감지 (데이터 수신 직후에도 체크)
                if (EndsWithPrompt(sb.ToString()))
                    return sb.ToString();
            }
            else
            {
                Thread.Sleep(100);
                idleMs += 100;

                // idle + 프롬프트 패턴 감지
                if (sb.Length > 0 && idleMs >= idleThreshold)
                {
                    if (EndsWithPrompt(sb.ToString()))
                        return sb.ToString();
                }
            }
        }

        if (!string.IsNullOrEmpty(waitText))
            AppendLog($"[TELNET] 대기 시간 초과: '{waitText}'");
        return sb.ToString();
    }

    /// <summary>Telnet IAC 명령을 처리하고 순수 텍스트 바이트만 반환</summary>
    private byte[] ProcessTelnetIAC(byte[] data, int length, NetworkStream stream)
    {
        const byte IAC = 255;  // Interpret As Command
        const byte WILL = 251;
        const byte WONT = 252;
        const byte DO = 253;
        const byte DONT = 254;
        const byte SB = 250;   // Subnegotiation Begin
        const byte SE = 240;   // Subnegotiation End

        var text = new List<byte>();
        int i = 0;

        while (i < length)
        {
            if (data[i] == IAC && i + 1 < length)
            {
                var cmd = data[i + 1];

                if ((cmd == DO || cmd == DONT) && i + 2 < length)
                {
                    var option = data[i + 2];
                    // DO 요청에는 WONT으로 거절 (옵션 지원 안 함)
                    stream.Write(new byte[] { IAC, WONT, option }, 0, 3);
                    i += 3;
                }
                else if ((cmd == WILL || cmd == WONT) && i + 2 < length)
                {
                    var option = data[i + 2];
                    // WILL 요청에는 DONT으로 응답
                    stream.Write(new byte[] { IAC, DONT, option }, 0, 3);
                    i += 3;
                }
                else if (cmd == SB)
                {
                    // 서브네고시에이션 건너뛰기: SE 찾을 때까지
                    i += 2;
                    while (i < length)
                    {
                        if (data[i] == IAC && i + 1 < length && data[i + 1] == SE)
                        {
                            i += 2;
                            break;
                        }
                        i++;
                    }
                }
                else if (cmd == IAC)
                {
                    // 이스케이프된 0xFF
                    text.Add(IAC);
                    i += 2;
                }
                else
                {
                    // 기타 IAC 명령 무시
                    i += 2;
                }
            }
            else
            {
                text.Add(data[i]);
                i++;
            }
        }

        return text.ToArray();
    }

    private void SendTelnet(NetworkStream stream, string text)
    {
        var data = Encoding.ASCII.GetBytes(text + "\r\n");
        stream.Write(data, 0, data.Length);
        stream.Flush();
    }

    private void ListFiles_ColumnClick(object? sender, ColumnClickEventArgs e)
    {
        if (e.Column == _sortColumn)
            _sortOrder = _sortOrder == SortOrder.Ascending ? SortOrder.Descending : SortOrder.Ascending;
        else
        {
            _sortColumn = e.Column;
            _sortOrder = SortOrder.Ascending;
        }

        listFiles.ListViewItemSorter = new ListViewItemComparer(_sortColumn, _sortOrder);
        listFiles.Sort();
    }

    private void LoadSettings()
    {
        txtPath.Text = _settings.Path;
        if (cboProtocol.Items.Contains(_settings.Protocol))
            cboProtocol.SelectedItem = _settings.Protocol;
        txtServerIP.Text = _settings.ServerIP;
        txtPort.Text = _settings.Port;
        txtUserID.Text = _settings.UserID;
        txtPassword.Text = _settings.Password;
        if (cboFtpMode.Items.Contains(_settings.FtpMode))
            cboFtpMode.SelectedItem = _settings.FtpMode;

        if (!string.IsNullOrEmpty(_settings.Module) && cboModule.Items.Contains(_settings.Module))
            cboModule.SelectedItem = _settings.Module;

        if (!string.IsNullOrEmpty(_settings.Path) && Directory.Exists(_settings.Path))
        {
            ExpandTreeToPath(_settings.Path);
            LoadFiles(_settings.Path);
        }
    }

    private void ExpandTreeToPath(string targetPath)
    {
        if (treeFolder.Nodes.Count == 0) return;

        var rootNode = treeFolder.Nodes[0];
        var fullPath = System.IO.Path.GetFullPath(targetPath).TrimEnd('\\');
        var drivePart = System.IO.Path.GetPathRoot(fullPath);
        if (string.IsNullOrEmpty(drivePart)) return;

        TreeNode? driveNode = null;
        foreach (TreeNode node in rootNode.Nodes)
        {
            if (string.Equals(node.Tag?.ToString(), drivePart, StringComparison.OrdinalIgnoreCase))
            {
                driveNode = node;
                break;
            }
        }
        if (driveNode == null) return;

        var currentNode = driveNode;
        currentNode.Expand();

        var relativePath = fullPath.Substring(drivePart.Length);
        var parts = relativePath.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
        var accumulated = drivePart;

        foreach (var part in parts)
        {
            accumulated = System.IO.Path.Combine(accumulated, part);
            TreeNode? found = null;
            foreach (TreeNode child in currentNode.Nodes)
            {
                var childTag = child.Tag?.ToString()?.TrimEnd('\\');
                if (string.Equals(childTag, accumulated.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                {
                    found = child;
                    break;
                }
            }
            if (found == null) break;

            found.Expand();
            currentNode = found;
        }

        treeFolder.SelectedNode = currentNode;
        currentNode.EnsureVisible();
    }

    private void SaveSettings()
    {
        _settings.Path = txtPath.Text;
        _settings.Module = cboModule.SelectedItem?.ToString() ?? "";
        _settings.Protocol = cboProtocol.SelectedItem?.ToString() ?? "SSH";
        _settings.ServerIP = txtServerIP.Text;
        _settings.Port = txtPort.Text;
        _settings.UserID = txtUserID.Text;
        _settings.Password = txtPassword.Text;
        _settings.FtpMode = cboFtpMode.SelectedItem?.ToString() ?? "Passive";
        _settings.Save();
    }

    public void AppendLog(string message)
    {
        if (txtLog.InvokeRequired)
        {
            txtLog.Invoke(new MethodInvoker(() => AppendLog(message)));
            return;
        }
        txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
        txtLog.SelectionStart = txtLog.TextLength;
        txtLog.ScrollToCaret();
    }

    public void AppendLogWarning(string message)
    {
        if (txtLog.InvokeRequired)
        {
            txtLog.Invoke(new MethodInvoker(() => AppendLogWarning(message)));
            return;
        }
        txtLog.SelectionStart = txtLog.TextLength;
        txtLog.SelectionLength = 0;
        txtLog.SelectionBackColor = Color.Red;
        txtLog.SelectionColor = Color.Yellow;
        txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
        txtLog.SelectionBackColor = txtLog.BackColor;
        txtLog.SelectionColor = txtLog.ForeColor;
        txtLog.SelectionStart = txtLog.TextLength;
        txtLog.ScrollToCaret();
    }

    private static readonly Regex AnsiRegex = new(@"\x1B[\[\(][?]?[0-9;]*[a-zA-Z~]|\x1B\].*?(\x07|\x1B\\)|\x1B[>=]", RegexOptions.Compiled);

    private static string StripAnsi(string text)
    {
        return AnsiRegex.Replace(text, "");
    }

    public void AppendTelnetOutput(string text)
    {
        if (txtTelnetOutput.InvokeRequired)
        {
            txtTelnetOutput.Invoke(new MethodInvoker(() => AppendTelnetOutput(text)));
            return;
        }

        var cleaned = StripAnsi(text);
        var defaultColor = txtTelnetOutput.ForeColor;
        var rules = _settings.HighlightRules;

        if (rules == null || rules.Count == 0)
        {
            txtTelnetOutput.AppendText(cleaned);
        }
        else
        {
            // 모든 키워드 매치 위치를 수집
            var highlights = new List<(int Start, int Length, Color FgColor, Color BgColor)>();
            foreach (var rule in rules)
            {
                if (string.IsNullOrEmpty(rule.Keyword)) continue;
                try
                {
                    var fgColor = ColorTranslator.FromHtml(rule.Color);
                    var bgColor = !string.IsNullOrEmpty(rule.BackColor)
                        ? ColorTranslator.FromHtml(rule.BackColor) : Color.Empty;
                    int idx = 0;
                    while ((idx = cleaned.IndexOf(rule.Keyword, idx, StringComparison.OrdinalIgnoreCase)) >= 0)
                    {
                        highlights.Add((idx, rule.Keyword.Length, fgColor, bgColor));
                        idx += rule.Keyword.Length;
                    }
                }
                catch { }
            }

            if (highlights.Count == 0)
            {
                txtTelnetOutput.AppendText(cleaned);
            }
            else
            {
                // 위치순 정렬
                highlights.Sort((a, b) => a.Start.CompareTo(b.Start));

                int pos = 0;
                foreach (var h in highlights)
                {
                    if (h.Start < pos) continue; // 겹치면 건너뜀

                    // 키워드 이전 텍스트 (기본 색)
                    if (h.Start > pos)
                    {
                        txtTelnetOutput.SelectionStart = txtTelnetOutput.TextLength;
                        txtTelnetOutput.SelectionLength = 0;
                        txtTelnetOutput.SelectionColor = defaultColor;
                        txtTelnetOutput.AppendText(cleaned.Substring(pos, h.Start - pos));
                    }

                    // 키워드 (강조 색)
                    txtTelnetOutput.SelectionStart = txtTelnetOutput.TextLength;
                    txtTelnetOutput.SelectionLength = 0;
                    txtTelnetOutput.SelectionColor = h.FgColor;
                    if (h.BgColor != Color.Empty)
                        txtTelnetOutput.SelectionBackColor = h.BgColor;
                    txtTelnetOutput.AppendText(cleaned.Substring(h.Start, h.Length));
                    txtTelnetOutput.SelectionBackColor = txtTelnetOutput.BackColor;

                    pos = h.Start + h.Length;
                }

                // 나머지 텍스트
                if (pos < cleaned.Length)
                {
                    txtTelnetOutput.SelectionStart = txtTelnetOutput.TextLength;
                    txtTelnetOutput.SelectionLength = 0;
                    txtTelnetOutput.SelectionColor = defaultColor;
                    txtTelnetOutput.AppendText(cleaned.Substring(pos));
                }
            }
        }

        txtTelnetOutput.SelectionStart = txtTelnetOutput.TextLength;
        txtTelnetOutput.ScrollToCaret();

        // 마커 패널 갱신
        highlightMarkerPanel.Invalidate();
    }

    private void UpdateHighlightMarkers()
    {
        _highlightMarkers.Clear();
        var totalLines = txtTelnetOutput.Lines.Length;
        if (totalLines == 0) return;

        var rules = _settings.HighlightRules;
        if (rules == null || rules.Count == 0) return;

        for (int i = 0; i < totalLines; i++)
        {
            var line = txtTelnetOutput.Lines[i];
            foreach (var rule in rules)
            {
                if (string.IsNullOrEmpty(rule.Keyword)) continue;
                if (line.IndexOf(rule.Keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    try
                    {
                        var color = ColorTranslator.FromHtml(rule.Color);
                        _highlightMarkers.Add(((float)i / totalLines, color));
                    }
                    catch { }
                    break; // 한 줄에 하나만
                }
            }
        }
    }

    private void HighlightMarkerPanel_Paint(object? sender, PaintEventArgs e)
    {
        UpdateHighlightMarkers();
        if (_highlightMarkers.Count == 0) return;

        var g = e.Graphics;
        var h = highlightMarkerPanel.Height;
        var w = highlightMarkerPanel.Width;

        foreach (var (ratio, color) in _highlightMarkers)
        {
            int y = (int)(ratio * h);
            using var brush = new SolidBrush(color);
            g.FillRectangle(brush, 0, y, w, 3);
        }
    }

    private void HighlightMarkerPanel_MouseClick(object? sender, MouseEventArgs e)
    {
        if (_highlightMarkers.Count == 0) return;

        var totalLines = txtTelnetOutput.Lines.Length;
        if (totalLines == 0) return;

        float clickRatio = (float)e.Y / highlightMarkerPanel.Height;
        int targetLine = (int)(clickRatio * totalLines);
        targetLine = Math.Max(0, Math.Min(targetLine, totalLines - 1));

        int charIndex = txtTelnetOutput.GetFirstCharIndexFromLine(targetLine);
        if (charIndex >= 0)
        {
            txtTelnetOutput.SelectionStart = charIndex;
            txtTelnetOutput.ScrollToCaret();
        }
    }
}

internal class ListViewItemComparer : System.Collections.IComparer
{
    private readonly int _column;
    private readonly SortOrder _order;

    public ListViewItemComparer(int column, SortOrder order)
    {
        _column = column;
        _order = order;
    }

    public int Compare(object? x, object? y)
    {
        if (x is not ListViewItem itemX || y is not ListViewItem itemY)
            return 0;

        int result;
        switch (_column)
        {
            case 1: // 크기
                var sizeX = itemX.SubItems[1].Tag is long lx ? lx : 0L;
                var sizeY = itemY.SubItems[1].Tag is long ly ? ly : 0L;
                result = sizeX.CompareTo(sizeY);
                break;
            case 2: // 수정일
                var dateX = itemX.SubItems[2].Tag is DateTime dx ? dx : DateTime.MinValue;
                var dateY = itemY.SubItems[2].Tag is DateTime dy ? dy : DateTime.MinValue;
                result = dateX.CompareTo(dateY);
                break;
            default:
                result = string.Compare(itemX.SubItems[_column].Text, itemY.SubItems[_column].Text, StringComparison.OrdinalIgnoreCase);
                break;
        }

        return _order == SortOrder.Descending ? -result : result;
    }
}
