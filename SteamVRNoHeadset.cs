// SteamVR을 헤드셋 없이 실행하도록 설정한다 (https://github.com/username223/SteamVRNoHeadset 자동화).
// 빌드: build.cmd (Windows 내장 csc.exe, C# 5 문법만 사용)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

static class Settings
{
    // 구역, 키, 값. default.vrsettings 대신 사용자 설정 파일에 넣어 SteamVR 업데이트에도 유지되게 한다.
    static readonly Tuple<string, string, object>[] Entries =
    {
        Tuple.Create("driver_null", "enable", (object)true),
        Tuple.Create("steamvr", "requireHmd", (object)false),
        Tuple.Create("steamvr", "forcedDriver", (object)"null"),
        Tuple.Create("steamvr", "activateMultipleDrivers", (object)true),
        // Headset Window는 끌 수 없고 좌표도 무시된다(컴포지터가 모니터 가운데에 둔다). 1x1로 줄여 안 보이게 한다.
        Tuple.Create("driver_null", "windowWidth", (object)1),
        Tuple.Create("driver_null", "windowHeight", (object)1),
        // 널 헤드셋은 움직임이 없어 곧바로 대기 상태가 된다. 그때 VR이 일시 정지되지 않게 한다.
        Tuple.Create("power", "pauseCompositorOnStandby", (object)false),
    };

    internal static Dictionary<string, object> Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new Dictionary<string, object>();
        object parsed;
        try { parsed = new JavaScriptSerializer().DeserializeObject(json); }
        catch (ArgumentException e) { throw new InvalidDataException("설정 파일을 해석할 수 없습니다.", e); }
        var root = parsed as Dictionary<string, object>;
        if (root == null) throw new InvalidDataException("설정 파일 형식이 올바르지 않습니다.");
        return root;
    }

    // 구역이 없으면 null
    static Dictionary<string, object> Section(Dictionary<string, object> root, string name)
    {
        object value;
        if (!root.TryGetValue(name, out value)) return null;
        var section = value as Dictionary<string, object>;
        if (section == null) throw new InvalidDataException("설정 파일의 " + name + " 항목 형식이 올바르지 않습니다.");
        return section;
    }

    public static string Apply(string json)
    {
        var root = Parse(json);
        foreach (var entry in Entries)
        {
            var section = Section(root, entry.Item1);
            if (section == null) root[entry.Item1] = section = new Dictionary<string, object>();
            section[entry.Item2] = entry.Item3;
        }
        return new JavaScriptSerializer().Serialize(root);
    }

    // 우리가 넣은 값과 같은 것만 지운다. 사용자가 따로 정한 값은 남긴다.
    public static string Revert(string json)
    {
        var root = Parse(json);
        foreach (var entry in Entries)
        {
            var section = Section(root, entry.Item1);
            object current;
            if (section == null || !section.TryGetValue(entry.Item2, out current)) continue;
            if (!Equals(current, entry.Item3)) continue;
            section.Remove(entry.Item2);
            if (section.Count == 0) root.Remove(entry.Item1);
        }
        return new JavaScriptSerializer().Serialize(root);
    }

    public static bool IsApplied(string json)
    {
        var root = Parse(json);
        foreach (var entry in Entries)
        {
            var section = Section(root, entry.Item1);
            object current;
            if (section == null || !section.TryGetValue(entry.Item2, out current)) return false;
            if (!Equals(current, entry.Item3)) return false;
        }
        return true;
    }
}

sealed class Backup
{
    public readonly string FilePath;
    public readonly DateTime Created;

    public Backup(string filePath, DateTime created)
    {
        FilePath = filePath;
        Created = created;
    }

    public override string ToString()
    {
        return Created.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }
}

static class SteamFiles
{
    // 백업 생성 시각은 파일 이름에 둔다. File.Copy가 수정 시각을 원본에서 가져오므로 파일 시각은 기준이 못 된다.
    const string BackupStamp = "yyyyMMdd-HHmmss";
    const string BackupExtension = ".bak";

    // SteamVR 자신이 설치 위치와 설정 폴더를 찾을 때 읽는 파일
    public static readonly string OpenVrPathsFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "openvr", "openvrpaths.vrpath");

    // Steam을 찾지 못하면 null
    public static string FindSteamDir()
    {
        var steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        if (string.IsNullOrEmpty(steam) || !Directory.Exists(steam)) return null;
        return Path.GetFullPath(steam);
    }

    // openvrpaths.vrpath에서 key 목록의 첫 항목. 파일이 없거나 깨졌으면 null을 돌려 다음 후보로 넘어가게 한다.
    static string FirstVrPath(string openVrPathsFile, string key)
    {
        if (!File.Exists(openVrPathsFile)) return null;
        Dictionary<string, object> root;
        try { root = Settings.Parse(File.ReadAllText(openVrPathsFile)); }
        catch (InvalidDataException) { return null; }
        object value;
        if (!root.TryGetValue(key, out value)) return null;
        var list = value as object[];
        return list != null && list.Length > 0 ? list[0] as string : null;
    }

    // 못 찾으면 null
    public static string FindSteamVRDir(string openVrPathsFile, string steamDir)
    {
        var candidates = new[]
        {
            FirstVrPath(openVrPathsFile, "runtime"),
            steamDir == null ? null : Path.Combine(steamDir, "steamapps", "common", "SteamVR"),
        };
        foreach (var dir in candidates)
            if (dir != null && IsSteamVRDir(dir)) return dir;
        return null;
    }

    public static bool IsSteamVRDir(string dir)
    {
        return File.Exists(Path.Combine(dir, "bin", "win64", "vrserver.exe"));
    }

    public static bool HasNullDriver(string steamVRDir)
    {
        return File.Exists(Path.Combine(steamVRDir, "drivers", "null", "bin", "win64", "driver_null.dll"));
    }

    // 설정 파일은 SteamVR 폴더가 아니라 Steam 본체의 config 폴더에 있다. 못 찾으면 null
    public static string FindConfigDir(string openVrPathsFile, string steamDir, string steamVRDir)
    {
        var candidates = new[]
        {
            FirstVrPath(openVrPathsFile, "config"),
            steamDir == null ? null : Path.Combine(steamDir, "config"),
            // 기본 라이브러리라면 <Steam>\steamapps\common\SteamVR 이므로 세 단계 위가 Steam 폴더다.
            steamVRDir == null ? null : Path.GetFullPath(Path.Combine(steamVRDir, "..", "..", "..", "config")),
        };
        foreach (var dir in candidates)
            if (dir != null && Directory.Exists(dir)) return dir;
        return null;
    }

    public static string ConfigPath(string configDir)
    {
        return Path.Combine(configDir, "steamvr.vrsettings");
    }

    public static bool IsSteamVRRunning()
    {
        return Process.GetProcessesByName("vrserver").Length > 0
            || Process.GetProcessesByName("vrmonitor").Length > 0;
    }

    public static string Read(string path)
    {
        return File.Exists(path) ? File.ReadAllText(path) : "";
    }

    static void Save(string path, string json)
    {
        // SteamVR의 파서가 BOM을 받지 못할 수 있어 BOM 없이 쓴다.
        File.WriteAllText(path, json, new UTF8Encoding(false));
    }

    // 백업할 파일이 없으면 false
    public static bool Backup(string path, DateTime now)
    {
        if (!File.Exists(path)) return false;
        File.Copy(path, path + "." + now.ToString(BackupStamp, CultureInfo.InvariantCulture) + BackupExtension, true);
        return true;
    }

    // 이미 켜져 있으면 아무것도 하지 않고 false. 백업이 하나도 없을 때만 원본을 자동으로 남긴다.
    public static bool Enable(string path, DateTime now)
    {
        var before = Read(path);
        if (Settings.IsApplied(before)) return false;
        var after = Settings.Apply(before);
        if (ListBackups(path).Count == 0) Backup(path, now);
        Save(path, after);
        return true;
    }

    // 되돌릴 파일이 없으면 false
    public static bool Disable(string path)
    {
        var before = Read(path);
        if (before.Length == 0) return false;
        Save(path, Settings.Revert(before));
        return true;
    }

    // 최신 백업이 앞
    public static List<Backup> ListBackups(string path)
    {
        var result = new List<Backup>();
        var dir = Path.GetDirectoryName(path);
        if (!Directory.Exists(dir)) return result;
        var prefix = Path.GetFileName(path) + ".";
        foreach (var file in Directory.GetFiles(dir, prefix + "*" + BackupExtension))
        {
            var name = Path.GetFileName(file);
            var stampLength = name.Length - prefix.Length - BackupExtension.Length;
            if (stampLength <= 0) continue;
            DateTime created;
            if (DateTime.TryParseExact(name.Substring(prefix.Length, stampLength), BackupStamp,
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out created))
                result.Add(new Backup(file, created));
        }
        result.Sort(delegate(Backup a, Backup b) { return b.Created.CompareTo(a.Created); });
        return result;
    }

    public static void Restore(string path, string backupFile)
    {
        File.Copy(backupFile, path, true);
    }
}

sealed class MainForm : Form
{
    string steamVRDir;
    string configDir;
    readonly Label checks = new Label();
    readonly Label status = new Label();
    readonly Label message = new Label();
    readonly Button enableButton = new Button();
    readonly Button revertButton = new Button();
    readonly TextBox pathBox = new TextBox();
    readonly Button browseButton = new Button();
    readonly ComboBox backupBox = new ComboBox();
    readonly Button backupButton = new Button();
    readonly Button restoreButton = new Button();
    readonly Button folderButton = new Button();

    public MainForm()
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = SystemFonts.MessageBoxFont;
        Text = "SteamVR No Headset";
        ClientSize = new Size(460, 382);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;

        var title = Caption("헤드셋 없이 SteamVR 사용", 18, 18);
        title.Font = new Font(Font.FontFamily, 13F, FontStyle.Bold);
        checks.SetBounds(20, 56, 420, 54);
        status.AutoSize = true;
        status.Location = new Point(20, 116);

        Setup(enableButton, "헤드셋 없이 사용 켜기", 20, 142, 205, 44, delegate { Change(true); });
        Setup(revertButton, "원래대로 되돌리기", 235, 142, 205, 44, delegate { Change(false); });

        pathBox.ReadOnly = true;
        pathBox.SetBounds(112, 208, 244, 23);
        Setup(browseButton, "변경…", 364, 207, 76, 26, ChooseSteamVRDir);

        backupBox.DropDownStyle = ComboBoxStyle.DropDownList;
        backupBox.SetBounds(112, 242, 328, 23);
        Setup(backupButton, "지금 백업", 112, 273, 104, 26, BackupNow);
        Setup(restoreButton, "복원", 224, 273, 104, 26, RestoreBackup);
        Setup(folderButton, "폴더 열기", 336, 273, 104, 26, OpenBackupFolder);

        message.SetBounds(20, 314, 420, 56);

        // 캡션을 입력 칸 바로 앞에 두어 화면 읽기 프로그램이 이름을 읽게 한다.
        Controls.AddRange(new Control[]
        {
            title, checks, status, enableButton, revertButton,
            Caption("SteamVR 폴더", 20, 212), pathBox, browseButton,
            Caption("백업", 20, 246), backupBox, backupButton, restoreButton, folderButton, message,
        });
        ResumeLayout(false);
        PerformLayout();

        try { Detect(null); }
        catch (Exception e) { message.Text = "경로를 찾지 못했습니다: " + e.Message; }
        ShowState();
    }

    static void Setup(Button button, string text, int x, int y, int width, int height, Action onClick)
    {
        button.Text = text;
        button.SetBounds(x, y, width, height);
        button.Click += delegate { onClick(); };
    }

    static Label Caption(string text, int x, int y)
    {
        var label = new Label();
        label.Text = text;
        label.AutoSize = true;
        label.Location = new Point(x, y);
        return label;
    }

    // chosenSteamVRDir가 null이면 SteamVR 폴더도 자동으로 찾는다.
    void Detect(string chosenSteamVRDir)
    {
        var steamDir = SteamFiles.FindSteamDir();
        steamVRDir = chosenSteamVRDir ?? SteamFiles.FindSteamVRDir(SteamFiles.OpenVrPathsFile, steamDir);
        configDir = SteamFiles.FindConfigDir(SteamFiles.OpenVrPathsFile, steamDir, steamVRDir);
    }

    // 색에만 기대지 않도록 기호와 문구로 구분한다.
    static string CheckLine(bool ok, string good, string bad)
    {
        return ok ? "✔ " + good : "✖ " + bad;
    }

    void ShowState()
    {
        var hasVR = steamVRDir != null;
        var hasConfig = configDir != null;
        pathBox.Text = hasVR ? steamVRDir : "찾지 못했습니다. [변경]으로 골라 주세요.";
        checks.Text = string.Join("\n",
            CheckLine(hasVR, "SteamVR 설치됨", "SteamVR 없음 → Steam에서 SteamVR을 설치해 주세요"),
            !hasVR ? "✖ 널 드라이버 확인 못 함 (SteamVR 없음)" : CheckLine(SteamFiles.HasNullDriver(steamVRDir),
                "널 드라이버 있음", "널 드라이버 없음 → SteamVR 파일 무결성 검사를 해 주세요"),
            CheckLine(hasConfig, "설정 폴더 찾음", "설정 폴더 없음 → Steam을 한 번 실행해 주세요"));
        // 쓸 곳이 없을 때만 막는다. 다른 점검은 감지가 틀릴 수 있어 막지 않는다.
        enableButton.Enabled = revertButton.Enabled = backupButton.Enabled = folderButton.Enabled = hasConfig;
        status.ForeColor = SystemColors.ControlText;
        status.Text = "현재 상태: 알 수 없음";
        var backups = new List<Backup>();
        try
        {
            if (hasConfig)
            {
                var path = SteamFiles.ConfigPath(configDir);
                backups = SteamFiles.ListBackups(path);
                var on = Settings.IsApplied(SteamFiles.Read(path));
                status.Text = on ? "현재 상태: 켜짐 (헤드셋 없이 사용)" : "현재 상태: 꺼짐 (일반 사용)";
                if (on) status.ForeColor = Color.FromArgb(0, 110, 0);
            }
        }
        catch (Exception e)
        {
            status.Text = "현재 상태를 읽지 못했습니다.";
            message.Text = e.Message;
        }
        backupBox.Items.Clear();
        foreach (var backup in backups) backupBox.Items.Add(backup);
        if (backups.Count == 0) backupBox.Items.Add("백업 없음");
        backupBox.SelectedIndex = 0;
        backupBox.Enabled = restoreButton.Enabled = backups.Count > 0;
    }

    // SteamVR은 종료할 때 설정 파일을 덮어쓰므로 실행 중에는 건드리지 않는다.
    bool BlockedBySteamVR()
    {
        if (!SteamFiles.IsSteamVRRunning()) return false;
        message.Text = "SteamVR이 실행 중입니다. SteamVR을 끈 뒤 다시 눌러 주세요.";
        return true;
    }

    void Change(bool enable)
    {
        try
        {
            if (BlockedBySteamVR()) return;
            var path = SteamFiles.ConfigPath(configDir);
            if (enable)
                message.Text = SteamFiles.Enable(path, DateTime.Now)
                    ? "켰습니다. 이제 SteamVR을 시작하면 헤드셋 없이 실행됩니다."
                    : "이미 켜져 있습니다.";
            else
                message.Text = SteamFiles.Disable(path)
                    ? "되돌렸습니다. 이제 SteamVR이 평소처럼 헤드셋을 사용합니다."
                    : "되돌릴 설정이 없습니다.";
            ShowState();
        }
        catch (Exception e)
        {
            message.Text = "실패했습니다: " + e.Message;
        }
    }

    void ChooseSteamVRDir()
    {
        using (var dialog = new FolderBrowserDialog())
        {
            dialog.Description = "SteamVR이 설치된 폴더를 골라 주세요.\n(Steam 라이브러리 → SteamVR 우클릭 → 관리 → 로컬 파일 보기)";
            dialog.ShowNewFolderButton = false;
            if (steamVRDir != null) dialog.SelectedPath = steamVRDir;
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                if (!SteamFiles.IsSteamVRDir(dialog.SelectedPath))
                {
                    message.Text = "SteamVR 폴더가 아닙니다. bin 폴더가 들어 있는 SteamVR 폴더를 골라 주세요.";
                    return;
                }
                // shortcut: 고른 경로는 저장하지 않는다. 자동 감지가 실패하는 PC가 많아지면 저장을 추가.
                Detect(dialog.SelectedPath);
                message.Text = "";
                ShowState();
            }
            catch (Exception e)
            {
                message.Text = "실패했습니다: " + e.Message;
            }
        }
    }

    void BackupNow()
    {
        try
        {
            message.Text = SteamFiles.Backup(SteamFiles.ConfigPath(configDir), DateTime.Now)
                ? "지금 설정을 백업했습니다."
                : "백업할 설정 파일이 없습니다.";
            ShowState();
        }
        catch (Exception e)
        {
            message.Text = "실패했습니다: " + e.Message;
        }
    }

    void OpenBackupFolder()
    {
        try
        {
            var backup = backupBox.SelectedItem as Backup;
            // 탐색기는 /select 대상이 없으면 엉뚱한 폴더를 열므로 파일이 있을 때만 쓴다.
            var target = backup != null && File.Exists(backup.FilePath)
                ? "/select,\"" + backup.FilePath + "\""
                : "\"" + configDir + "\"";
            Process.Start("explorer.exe", target);
        }
        catch (Exception e)
        {
            message.Text = "폴더를 열지 못했습니다: " + e.Message;
        }
    }

    void RestoreBackup()
    {
        var backup = backupBox.SelectedItem as Backup;
        if (backup == null) return;
        try
        {
            if (BlockedBySteamVR()) return;
            var answer = MessageBox.Show(this,
                backup + " 백업으로 복원할까요?\n그 뒤에 바뀐 SteamVR 설정은 모두 사라집니다.",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes) return;
            SteamFiles.Restore(SteamFiles.ConfigPath(configDir), backup.FilePath);
            message.Text = backup + " 백업으로 복원했습니다.";
            ShowState();
        }
        catch (Exception e)
        {
            message.Text = "실패했습니다: " + e.Message;
        }
    }
}

static class SelfTest
{
    const string Sample =
        "{\"stretchsense_tracker_settings\":{\"left_tracker_source\":0},\"steamvr\":{\"supersampleScale\":1.5}}";

    static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception("FAIL: " + name);
    }

    static Dictionary<string, object> Get(string json, string section)
    {
        object value;
        return Settings.Parse(json).TryGetValue(section, out value) ? (Dictionary<string, object>)value : null;
    }

    static string NewTempDir()
    {
        return Path.Combine(Path.GetTempPath(), "SteamVRNoHeadset-selftest-" + Guid.NewGuid().ToString("N"));
    }

    static void Touch(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file, "");
    }

    public static int Run()
    {
        try
        {
            Logic();
            Files();
            Detection();
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e.Message);
            return 1;
        }
    }

    static void Logic()
    {
        var applied = Settings.Apply(Sample);
        Check(Settings.IsApplied(applied), "apply sets every value");
        Check(Equals(Get(applied, "driver_null")["enable"], true), "apply enables null driver");
        Check(Equals(Get(applied, "driver_null")["windowWidth"], 1), "apply shrinks the headset window");
        Check(Equals(Get(applied, "power")["pauseCompositorOnStandby"], false), "apply stops pausing on standby");
        Check(Equals(Get(applied, "steamvr")["forcedDriver"], "null"), "apply forces null driver");
        Check(Equals(Get(applied, "stretchsense_tracker_settings")["left_tracker_source"], 0), "apply keeps other sections");
        Check(Convert.ToDouble(Get(applied, "steamvr")["supersampleScale"]) == 1.5, "apply keeps other steamvr keys");
        Check(Settings.Apply(applied) == applied, "apply twice changes nothing");
        Check(Settings.IsApplied(Settings.Apply("")), "apply works on an empty file");
        Check(!Settings.IsApplied(Sample), "untouched file reads as off");

        var reverted = Settings.Revert(applied);
        Check(Get(reverted, "driver_null") == null && Get(reverted, "power") == null, "revert removes emptied sections");
        Check(Get(reverted, "steamvr").Count == 1, "revert removes only our steamvr keys");
        Check(Convert.ToDouble(Get(reverted, "steamvr")["supersampleScale"]) == 1.5, "revert keeps other steamvr keys");
        Check(Get(reverted, "stretchsense_tracker_settings") != null, "revert keeps other sections");

        var custom = Settings.Revert("{\"steamvr\":{\"forcedDriver\":\"alvr_server\"}}");
        Check(Equals(Get(custom, "steamvr")["forcedDriver"], "alvr_server"), "revert keeps a value the user chose");

        foreach (var bad in new[] { "[1]", "{\"steamvr\":3}", "{not json" })
        {
            try { Settings.Apply(bad); Check(false, "rejects " + bad); }
            catch (InvalidDataException) { }
        }
    }

    static void Files()
    {
        var configDir = NewTempDir();
        var path = SteamFiles.ConfigPath(configDir);
        var first = new DateTime(2026, 1, 2, 3, 4, 5);
        var second = first.AddDays(1);
        try
        {
            Check(!SteamFiles.Disable(path) && !File.Exists(path), "disable without a file writes nothing");
            Check(!SteamFiles.Backup(path, first), "backup without a file does nothing");
            Directory.CreateDirectory(configDir);
            File.WriteAllText(path, Sample);

            Check(SteamFiles.Enable(path, first), "enable changes the file");
            Check(Settings.IsApplied(SteamFiles.Read(path)), "enable writes the settings");
            Check(File.ReadAllBytes(path)[0] == (byte)'{', "file is written without a BOM");
            Check(!SteamFiles.Enable(path, second), "enable when already on does nothing");
            var backups = SteamFiles.ListBackups(path);
            Check(backups.Count == 1 && backups[0].Created == first, "enable makes one backup named by its time");
            Check(File.ReadAllText(backups[0].FilePath) == Sample, "backup holds the file from before enabling");

            Check(SteamFiles.Disable(path) && !Settings.IsApplied(SteamFiles.Read(path)), "disable turns it off");
            Check(File.ReadAllText(backups[0].FilePath) == Sample, "disable leaves the backup alone");

            File.WriteAllText(path + ".bak", "x");
            File.WriteAllText(path + ".junk.bak", "x");
            Check(SteamFiles.Enable(path, second), "enable again changes the file");
            Check(SteamFiles.ListBackups(path).Count == 1, "enable makes no backup when one already exists");
            Check(SteamFiles.Backup(path, second), "backup now makes a backup");
            backups = SteamFiles.ListBackups(path);
            Check(backups.Count == 2 && backups[0].Created == second, "backups list newest first and skip other files");
            Check(File.ReadAllText(backups[0].FilePath) == File.ReadAllText(path), "backup now holds the current file");

            SteamFiles.Restore(path, backups[1].FilePath);
            Check(File.ReadAllText(path) == Sample, "restore brings back the original file");
        }
        finally
        {
            if (Directory.Exists(configDir)) Directory.Delete(configDir, true);
        }
    }

    static void Detection()
    {
        var root = NewTempDir();
        var steam = Path.Combine(root, "Steam");
        var steamConfig = Path.Combine(steam, "config");
        var defaultVR = Path.Combine(steam, "steamapps", "common", "SteamVR");
        var otherVR = Path.Combine(root, "Library", "steamapps", "common", "SteamVR");
        var otherConfig = Path.Combine(root, "OtherConfig");
        var vrPaths = Path.Combine(root, "openvrpaths.vrpath");
        try
        {
            Check(SteamFiles.FindSteamVRDir(vrPaths, steam) == null, "no SteamVR anywhere finds nothing");
            Check(SteamFiles.FindConfigDir(vrPaths, steam, null) == null, "no config anywhere finds nothing");

            Touch(Path.Combine(defaultVR, "bin", "win64", "vrserver.exe"));
            Directory.CreateDirectory(steamConfig);
            Check(SteamFiles.FindSteamVRDir(vrPaths, steam) == defaultVR, "without openvrpaths the default library is used");
            Check(SteamFiles.FindConfigDir(vrPaths, steam, defaultVR) == steamConfig, "without openvrpaths the steam config is used");
            Check(SteamFiles.FindConfigDir(vrPaths, null, defaultVR) == steamConfig, "config is derived from the SteamVR folder");
            Check(!SteamFiles.HasNullDriver(defaultVR), "a missing null driver is reported");
            Touch(Path.Combine(defaultVR, "drivers", "null", "bin", "win64", "driver_null.dll"));
            Check(SteamFiles.HasNullDriver(defaultVR), "a present null driver is reported");

            File.WriteAllText(vrPaths, new JavaScriptSerializer().Serialize(new Dictionary<string, object>
            {
                { "runtime", new[] { otherVR } },
                { "config", new[] { otherConfig } },
            }));
            Check(SteamFiles.FindSteamVRDir(vrPaths, steam) == defaultVR, "a stale runtime entry is skipped");
            Check(SteamFiles.FindConfigDir(vrPaths, steam, defaultVR) == steamConfig, "a stale config entry is skipped");
            Touch(Path.Combine(otherVR, "bin", "win64", "vrserver.exe"));
            Directory.CreateDirectory(otherConfig);
            Check(SteamFiles.FindSteamVRDir(vrPaths, steam) == otherVR, "the openvrpaths runtime wins");
            Check(SteamFiles.FindConfigDir(vrPaths, steam, otherVR) == otherConfig, "the openvrpaths config wins");

            File.WriteAllText(vrPaths, "{broken");
            Check(SteamFiles.FindSteamVRDir(vrPaths, steam) == defaultVR, "a broken openvrpaths is skipped");
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}

static class Program
{
    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--selftest") return SelfTest.Run();
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
        return 0;
    }
}
