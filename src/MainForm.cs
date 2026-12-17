using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Keban
{
    public class MainForm : Form
    {
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };
        private readonly AppConfig config = new AppConfig();
        private readonly List<CourseNode> courses = new List<CourseNode>();
        private readonly List<TaskItem> allTasks = new List<TaskItem>();
        private readonly HashSet<CoreWebView2Frame> scanFrames = new HashSet<CoreWebView2Frame>();
        private readonly HashSet<CoreWebView2Frame> taskFrames = new HashSet<CoreWebView2Frame>();

        private SplitContainer split;
        private WebView2 dashView;
        private TabControl rightTabs;
        private WebView2 scanView;
        private WebView2 taskView;

        private bool dashReady = false;
        private bool loggedIn = false;
        private bool autoScanTriggered = false;
        private bool busy = false;
        private string phase = "idle";
        private string message = "正在启动学习通环境…";
        private string detail = "请稍候";
        private string balanceText = "余额待查询";
        private int progressMax = 1;
        private int progressVal = 0;
        private int activeTaskId = 0;
        private int nextTaskId = 1;
        private int doneSeq = 0;
        private string completedAt = "";
        private string lastPopupUrl = "";
        private CancellationTokenSource runCts;

        private readonly string appDir;

        public MainForm()
        {
            appDir = AppDomain.CurrentDomain.BaseDirectory;
            Text = "课伴 14.0（四级目录 · 问卷与讨论增强版）";
            AutoScaleMode = AutoScaleMode.None;
            var wa = Screen.PrimaryScreen.WorkingArea;
            Width = Math.Max(1200, (int)(wa.Width * 0.92));
            Height = Math.Max(760, (int)(wa.Height * 0.90));
            MinimumSize = new Size(960, 640);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei UI", 9.5f);

            split = new SplitContainer();
            split.Size = new Size(Width - 20, Height - 40);
            split.Dock = DockStyle.Fill;
            split.Panel1MinSize = 360;
            split.Panel2MinSize = 540;
            split.SplitterDistance = Math.Max(420, (int)(Width * 0.36));

            dashView = new WebView2 { Dock = DockStyle.Fill };
            split.Panel1.Controls.Add(dashView);

            rightTabs = new TabControl { Dock = DockStyle.Fill };
            var tabScan = new TabPage("学习通登录 / 章节执行画面");
            var tabTask = new TabPage("独立作业 / 问卷 / 讨论详情页");
            scanView = new WebView2 { Dock = DockStyle.Fill };
            taskView = new WebView2 { Dock = DockStyle.Fill };
            tabScan.Controls.Add(scanView);
            tabTask.Controls.Add(taskView);
            rightTabs.TabPages.Add(tabScan);
            rightTabs.TabPages.Add(tabTask);
            split.Panel2.Controls.Add(rightTabs);

            Controls.Add(split);
            Load += MainForm_Load;
            FormClosing += MainForm_FormClosing;
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            CancelRun();
        }

        private async void MainForm_Load(object sender, EventArgs e)
        {
            try
            {
                string dashProfile = Path.Combine(appDir, "HomeworkProfile");
                string platProfile = Path.Combine(appDir, "PlatformProfile");
                var dashEnv = await CoreWebView2Environment.CreateAsync(null, dashProfile);
                var platEnv = await CoreWebView2Environment.CreateAsync(null, platProfile);

                await dashView.EnsureCoreWebView2Async(dashEnv);
                await scanView.EnsureCoreWebView2Async(platEnv);
                await taskView.EnsureCoreWebView2Async(platEnv);

                dashView.CoreWebView2.WebMessageReceived += DashView_WebMessageReceived;
                dashView.NavigateToString(DashboardHtml.Content);

                ConfigureChaoxingView(scanView, scanFrames, true);
                ConfigureChaoxingView(taskView, taskFrames, false);

                ApplyMute();
                ApplyRightZoom();
                scanView.CoreWebView2.Navigate("https://i.chaoxing.com/");
                SetStatus("idle", "请在右侧扫码登录学习通", "登录成功后将自动识别全部科目与四级目录。");
                await RefreshBalanceAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show("启动 WebView2 失败：" + ex.Message, "课伴 14.0", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ConfigureChaoxingView(WebView2 view, HashSet<CoreWebView2Frame> frameSet, bool isScan)
        {
            var core = view.CoreWebView2;
            core.FrameCreated += (s, args) => AttachFrame(args.Frame, frameSet);

            // Key Fix: Never swallow Chaoxing discussion/survey/vote popups!
            // Redirect safe official Chaoxing popups into taskView so cross-subdomain & standalone pages work!
            core.NewWindowRequested += (s, args) =>
            {
                args.Handled = true;
                string uri = args.Uri ?? "";
                if (IsSafeChaoxingUrl(uri))
                {
                    lastPopupUrl = uri;
                    if (isScan)
                    {
                        if (Regex.IsMatch(uri, @"/mycourse/(?:mooc2/)?studentstudy", RegexOptions.IgnoreCase))
                        {
                            core.Navigate(uri);
                        }
                        else
                        {
                            taskFrames.Clear();
                            taskView.CoreWebView2.Navigate(uri);
                        }
                    }
                    else
                    {
                        core.Navigate(uri);
                    }
                }
            };

            core.NavigationStarting += (s, args) =>
            {
                string uri = args.Uri ?? "";
                if (uri == "about:blank") return;
                // Block exam pages and non-Chaoxing navigation for safety
                if (!IsAllowedChaoxingHost(uri) || Regex.IsMatch(uri, @"/(?:exam|onlineexam)(?:/|$)", RegexOptions.IgnoreCase))
                {
                    args.Cancel = true;
                }
            };

            if (isScan)
            {
                core.NavigationCompleted += (s, args) =>
                {
                    string uri = core.Source ?? "";
                    bool isLoginPage = Regex.IsMatch(uri, @"passport|login|sso|auth", RegexOptions.IgnoreCase);
                    if (!isLoginPage && Regex.IsMatch(uri, @"i\.chaoxing\.com", RegexOptions.IgnoreCase))
                    {
                        if (!loggedIn)
                        {
                            loggedIn = true;
                            SetStatus("idle", "已登录学习通", "正在准备自动巡检全部科目…");
                            if (!autoScanTriggered)
                            {
                                autoScanTriggered = true;
                                BeginScanAndRun(false);
                            }
                        }
                    }
                    else if (isLoginPage && loggedIn)
                    {
                        loggedIn = false;
                        autoScanTriggered = false;
                        CancelRun();
                        SetStatus("warn", "登录状态已退出", "请在右侧重新扫码登录学习通。");
                    }
                };
            }
        }

        private void AttachFrame(CoreWebView2Frame frame, HashSet<CoreWebView2Frame> set)
        {
            if (frame == null) return;
            set.Add(frame);
            frame.Destroyed += (s, e) => { set.Remove(frame); };
            frame.FrameCreated += (s, e) => AttachFrame(e.Frame, set);
        }

        private static bool IsAllowedChaoxingHost(string uri)
        {
            Uri u;
            if (!Uri.TryCreate(uri, UriKind.Absolute, out u)) return false;
            if (u.Scheme != "https" && u.Scheme != "http") return false;
            return Regex.IsMatch(u.Host, @"(^|\.)(chaoxing|xuexitong)\.com$", RegexOptions.IgnoreCase);
        }

        private static bool IsSafeChaoxingUrl(string uri)
        {
            if (!IsAllowedChaoxingHost(uri)) return false;
            return !Regex.IsMatch(uri, @"/(?:exam|login|passport|logout|signout)(?:/|$)", RegexOptions.IgnoreCase);
        }

        private void ApplyMute()
        {
            try
            {
                if (scanView.CoreWebView2 != null) scanView.CoreWebView2.IsMuted = config.muted;
                if (taskView.CoreWebView2 != null) taskView.CoreWebView2.IsMuted = config.muted;
            }
            catch { }
        }

        private void ApplyRightZoom()
        {
            try
            {
                double z = config.rightZoom > 0.5 && config.rightZoom <= 1.5 ? config.rightZoom : 0.85;
                if (scanView != null) scanView.ZoomFactor = z;
                if (taskView != null) taskView.ZoomFactor = z;
            }
            catch { }
        }

        private async void DashView_WebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                var msg = json.DeserializeObject(e.WebMessageAsJson) as Dictionary<string, object>;
                if (msg == null || !msg.ContainsKey("action")) return;
                string act = Convert.ToString(msg["action"]);

                if (act == "ready")
                {
                    dashReady = true;
                    PushState();
                }
                else if (act == "config")
                {
                    config.autoPlay = GetBool(msg, "autoPlay", config.autoPlay);
                    config.autoWork = GetBool(msg, "autoWork", config.autoWork);
                    config.autoSubmitHomework = GetBool(msg, "autoSubmitHomework", config.autoSubmitHomework);
                    config.autoSubmit = GetBool(msg, "autoSubmit", config.autoSubmit);
                    config.autoVote = GetBool(msg, "autoVote", config.autoVote);
                    config.muted = GetBool(msg, "muted", config.muted);
                    config.playbackRate = GetDouble(msg, "playbackRate", config.playbackRate);
                    config.rightZoom = GetDouble(msg, "rightZoom", config.rightZoom);
                    config.modelProvider = GetStr(msg, "modelProvider", config.modelProvider);
                    ApplyMute();
                    ApplyRightZoom();
                    PushState();
                }
                else if (act == "configKey")
                {
                    if (DeepSeekClient.ShowConfigDialog(this))
                    {
                        await RefreshBalanceAsync();
                    }
                }
                else if (act == "refreshBalance")
                {
                    await RefreshBalanceAsync();
                }
                else if (act == "scan")
                {
                    BeginScanAndRun(false);
                }
                else if (act == "runAll")
                {
                    BeginScanAndRun(true);
                }
                else if (act == "stop")
                {
                    CancelRun();
                    SetStatus("warn", "已停止当前操作", "已保留当前检查进度与列表。");
                }
                else if (act == "runOne")
                {
                    int id = GetInt(msg, "id", 0);
                    var t = allTasks.FirstOrDefault(x => x.id == id);
                    if (t != null && !busy) BeginRunSingle(t);
                }
                else if (act == "openOne")
                {
                    int id = GetInt(msg, "id", 0);
                    var t = allTasks.FirstOrDefault(x => x.id == id);
                    if (t != null) OpenTaskInRightPane(t);
                }
            }
            catch { }
        }

        private async Task RefreshBalanceAsync()
        {
            balanceText = "正在查询 DeepSeek 余额…";
            PushState();
            balanceText = await DeepSeekClient.QueryBalanceAsync(CancellationToken.None);
            PushState();
        }

        private void CancelRun()
        {
            if (runCts != null)
            {
                try { runCts.Cancel(); } catch { }
                runCts = null;
            }
            busy = false;
            activeTaskId = 0;
        }

        private void SetStatus(string ph, string msg, string det)
        {
            phase = ph;
            message = msg;
            detail = det;
            PushState();
        }

        private void PushState()
        {
            if (!dashReady || dashView.CoreWebView2 == null) return;
            try
            {
                var payload = new Dictionary<string, object>
                {
                    { "type", "state" },
                    { "loggedIn", loggedIn },
                    { "busy", busy },
                    { "phase", phase },
                    { "message", message },
                    { "detail", detail },
                    { "balanceText", balanceText },
                    { "progressMax", progressMax },
                    { "progressVal", progressVal },
                    { "activeTaskId", activeTaskId },
                    { "doneSeq", doneSeq },
                    { "completedAt", completedAt },
                    { "config", config },
                    { "courses", courses },
                    { "tasks", allTasks }
                };
                dashView.CoreWebView2.PostWebMessageAsJson(json.Serialize(payload));
            }
            catch { }
        }

        private void OpenTaskInRightPane(TaskItem t)
        {
            string targetUrl = !string.IsNullOrEmpty(t.url) ? t.url : t.lessonUrl;
            if (!string.IsNullOrEmpty(targetUrl) && IsSafeChaoxingUrl(targetUrl))
            {
                rightTabs.SelectedIndex = 1;
                taskFrames.Clear();
                taskView.CoreWebView2.Navigate(targetUrl);
            }
        }

        private async Task<Dictionary<string, object>> EvalTopAsync(WebView2 view, string script)
        {
            try
            {
                string raw = await view.CoreWebView2.ExecuteScriptAsync(script);
                if (string.IsNullOrEmpty(raw) || raw == "null") return null;
                return json.DeserializeObject(raw) as Dictionary<string, object>;
            }
            catch { return null; }
        }

        // Executes script in top document AND every live child CoreWebView2Frame (including cross-subdomain frames!)
        private async Task<Tuple<CoreWebView2Frame, Dictionary<string, object>>> EvalAllFramesAsync(WebView2 view, HashSet<CoreWebView2Frame> frames, string script)
        {
            var topRes = await EvalTopAsync(view, script);
            if (topRes != null && GetBool(topRes, "ok", false))
                return Tuple.Create<CoreWebView2Frame, Dictionary<string, object>>(null, topRes);

            var snapshot = frames.ToList();
            for (int i = 0; i < snapshot.Count; i++)
            {
                var f = snapshot[i];
                try
                {
                    if (f.IsDestroyed() != 0) { frames.Remove(f); continue; }
                    string raw = await f.ExecuteScriptAsync(script);
                    if (string.IsNullOrEmpty(raw) || raw == "null") continue;
                    var obj = json.DeserializeObject(raw) as Dictionary<string, object>;
                    if (obj != null && GetBool(obj, "ok", false))
                        return Tuple.Create(f, obj);
                }
                catch { }
            }
            return null;
        }

        private async Task<Dictionary<string, object>> EvalOnFrameAsync(WebView2 view, CoreWebView2Frame frame, string script)
        {
            try
            {
                string raw = frame == null
                    ? await view.CoreWebView2.ExecuteScriptAsync(script)
                    : await frame.ExecuteScriptAsync(script);
                if (string.IsNullOrEmpty(raw) || raw == "null") return null;
                return json.DeserializeObject(raw) as Dictionary<string, object>;
            }
            catch { return null; }
        }

        private async Task<Tuple<CoreWebView2Frame, Dictionary<string, object>>> WaitFramesAsync(WebView2 view, HashSet<CoreWebView2Frame> frames, string script, int timeoutSec, CancellationToken ct)
        {
            DateTime end = DateTime.UtcNow.AddSeconds(timeoutSec);
            while (DateTime.UtcNow < end)
            {
                ct.ThrowIfCancellationRequested();
                var res = await EvalAllFramesAsync(view, frames, script);
                if (res != null) return res;
                await Task.Delay(350, ct);
            }
            return null;
        }

        private async void BeginScanAndRun(bool runOnly)
        {
            if (busy || !loggedIn) return;
            CancelRun();
            runCts = new CancellationTokenSource();
            var ct = runCts.Token;
            busy = true;
            PushState();

            try
            {
                if (!runOnly)
                {
                    await ScanAllCoursesAsync(ct);
                }

                // Execute tasks in strict 4-tier order: Course -> Chapter -> Lesson -> (Video first, then Work/Survey/Discussion/Vote)
                if (runOnly || config.autoPlay || config.autoWork)
                {
                    await ExecuteAllPendingTasksAsync(ct);
                }

                int left = allTasks.Count(t => t.state != "done");
                bool allDone = left == 0 && courses.Count > 0 && courses.All(c => c.status != "目录未读全");
                if (allDone)
                {
                    doneSeq++;
                    completedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    SetStatus("done", "全部作业已完成 · 已检查 " + courses.Count + " 门课程",
                        "所有课程的视频、作业、问卷与讨论均已完成！");
                }
                else
                {
                    SetStatus("done", "检查与处理完成 · 已检查 " + courses.Count + " 门课程",
                        left == 0 ? "部分课程目录未读全，请在左侧四级目录中核对。" : ("剩余 " + left + " 项需核对，可在左侧四级目录中查看。"));
                }
            }
            catch (OperationCanceledException)
            {
                SetStatus("warn", "已停止", "已保留当前进度。");
            }
            catch (Exception ex)
            {
                SetStatus("error", "运行出现异常", ex.Message);
            }
            finally
            {
                busy = false;
                activeTaskId = 0;
                PushState();
            }
        }

        private async void BeginRunSingle(TaskItem task)
        {
            if (busy || !loggedIn) return;
            CancelRun();
            runCts = new CancellationTokenSource();
            var ct = runCts.Token;
            busy = true;
            PushState();
            try
            {
                await ExecuteSingleTaskAsync(task, ct);
                int left = allTasks.Count(t => t.state != "done");
                bool allDone = left == 0 && courses.Count > 0 && courses.All(c => c.status != "目录未读全");
                if (allDone)
                {
                    doneSeq++;
                    completedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    SetStatus("done", "全部作业已完成 · 已检查 " + courses.Count + " 门课程",
                        "所有课程的视频、作业、问卷与讨论均已完成！");
                }
                else
                {
                    SetStatus("done", "单项处理结束", task.lessonName + " · " + task.name + "：" + task.status);
                }
            }
            catch (OperationCanceledException)
            {
                SetStatus("warn", "已停止", "");
            }
            catch (Exception ex)
            {
                task.status = "处理异常: " + ex.Message;
                SetStatus("error", "处理失败", ex.Message);
            }
            finally
            {
                busy = false;
                activeTaskId = 0;
                PushState();
            }
        }

        private async Task ScanAllCoursesAsync(CancellationToken ct)
        {
            courses.Clear();
            allTasks.Clear();
            nextTaskId = 1;
            completedAt = "";
            rightTabs.SelectedIndex = 0;

            SetStatus("scan", "正在读取「我学的课」", "扫描全部科目列表…");
            scanFrames.Clear();
            scanView.CoreWebView2.Navigate("https://i.chaoxing.com/");
            var listRes = await WaitFramesAsync(scanView, scanFrames, ChaoxingScripts.ScanCourses, 16, ct);
            if (listRes == null || !listRes.Item2.ContainsKey("rows"))
            {
                throw new Exception("未读取到课程列表，请确认右侧已登录学习通。");
            }

            var rawCourses = listRes.Item2["rows"] as object[];
            if (rawCourses == null) rawCourses = new object[0];
            for (int i = 0; i < rawCourses.Length; i++)
            {
                var d = rawCourses[i] as Dictionary<string, object>;
                if (d == null) continue;
                courses.Add(new CourseNode
                {
                    id = i + 1,
                    key = GetStr(d, "key", ""),
                    name = GetStr(d, "name", "未命名课程"),
                    url = GetStr(d, "url", "")
                });
            }

            progressMax = Math.Max(1, courses.Count);
            progressVal = 0;
            PushState();

            for (int ci = 0; ci < courses.Count; ci++)
            {
                ct.ThrowIfCancellationRequested();
                var course = courses[ci];
                course.status = "检查中…";
                progressVal = ci;
                SetStatus("scan", "正在检查第 " + (ci + 1) + "/" + courses.Count + " 门：" + course.name, "打开课程主页…");

                scanFrames.Clear();
                scanView.CoreWebView2.Navigate(course.url);
                await Task.Delay(900, ct);

                // 1) Check standalone works (supports both 作业 and 任务!)
                var workMenu = await WaitFramesAsync(scanView, scanFrames, ChaoxingScripts.ClickMenu("work"), 6, ct);
                if (workMenu != null && GetStr(workMenu.Item2, "matched", "") == "作业")
                {
                    await Task.Delay(700, ct);
                    var wRes = await WaitFramesAsync(scanView, scanFrames, ChaoxingScripts.ScanWorks, 6, ct);
                    if (wRes != null && wRes.Item2.ContainsKey("rows"))
                    {
                        var wRows = wRes.Item2["rows"] as object[];
                        if (wRows != null)
                        {
                            for (int wi = 0; wi < wRows.Length; wi++)
                            {
                                var wd = wRows[wi] as Dictionary<string, object>;
                                if (wd == null) continue;
                                var t = new TaskItem
                                {
                                    id = nextTaskId++,
                                    courseId = course.id,
                                    courseKey = course.key,
                                    courseName = course.name,
                                    chapterTitle = "科目独立作业",
                                    lessonName = "作业列表",
                                    kind = "work",
                                    state = GetStr(wd, "state", "work"),
                                    name = GetStr(wd, "name", "作业"),
                                    status = GetStr(wd, "status", "待完成"),
                                    date = GetStr(wd, "date", ""),
                                    url = GetStr(wd, "url", "")
                                };
                                course.standaloneWorks.Add(t);
                                allTasks.Add(t);
                            }
                        }
                    }
                }

                // 2) Check 4-tier chapter tree
                SetStatus("scan", "正在检查第 " + (ci + 1) + "/" + courses.Count + " 门：" + course.name, "读取大章与小节目录…");
                await WaitFramesAsync(scanView, scanFrames, ChaoxingScripts.ClickMenu("chapters"), 6, ct);
                await Task.Delay(700, ct);

                var chRes = await WaitFramesAsync(scanView, scanFrames, ChaoxingScripts.ScanChaptersTree, 10, ct);
                if (chRes == null || !chRes.Item2.ContainsKey("rows"))
                {
                    course.status = "目录未读全";
                    course.note = "未能读取章节目录";
                    PushState();
                    continue;
                }

                course.totalSections = GetInt(chRes.Item2, "totalSections", 0);
                var rawLessons = chRes.Item2["rows"] as object[];
                if (rawLessons == null) rawLessons = new object[0];

                var pendingLessons = new List<LessonNode>();
                for (int li = 0; li < rawLessons.Length; li++)
                {
                    var ld = rawLessons[li] as Dictionary<string, object>;
                    if (ld == null) continue;
                    var ln = new LessonNode
                    {
                        key = GetStr(ld, "key", ""),
                        name = GetStr(ld, "name", "小节"),
                        chapterTitle = GetStr(ld, "chapterTitle", "课程章节"),
                        url = GetStr(ld, "url", ""),
                        pendingCount = GetInt(ld, "pendingCount", 0)
                    };
                    if (GetBool(ld, "locked", false))
                    {
                        ln.status = "未开放或已锁定";
                        AddLessonToCourse(course, ln);
                        continue;
                    }
                    pendingLessons.Add(ln);
                    AddLessonToCourse(course, ln);
                }

                // Inspect each pending lesson directly
                bool inStudy = false;
                for (int li = 0; li < pendingLessons.Count; li++)
                {
                    ct.ThrowIfCancellationRequested();
                    var ln = pendingLessons[li];
                    SetStatus("scan", "第 " + (ci + 1) + "/" + courses.Count + " 门 · " + course.name,
                        "核对小节 (" + (li + 1) + "/" + pendingLessons.Count + ")：" + ln.name);

                    bool opened = await NavigateToLessonAsync(ln, inStudy, ct);
                    if (!opened)
                    {
                        ln.status = "未打开该小节";
                        continue;
                    }
                    inStudy = true;
                    if (string.IsNullOrEmpty(ln.url)) ln.url = scanView.CoreWebView2.Source;

                    // Inspect all tabs in this lesson
                    int totalTabs = 1;
                    for (int tab = 0; tab < totalTabs && tab < 12; tab++)
                    {
                        var cardsRes = await WaitCardsReadyAsync(ln.key, tab, ct);
                        if (cardsRes == null) break;
                        totalTabs = Math.Max(totalTabs, GetInt(cardsRes, "totalTabs", 1));
                        var cardRows = cardsRes.ContainsKey("rows") ? cardsRes["rows"] as object[] : null;
                        if (cardRows == null) continue;
                        for (int ri = 0; ri < cardRows.Length; ri++)
                        {
                            var rd = cardRows[ri] as Dictionary<string, object>;
                            if (rd == null) continue;
                            if (GetStr(rd, "state", "") == "done") continue;
                            var task = new TaskItem
                            {
                                id = nextTaskId++,
                                courseId = course.id,
                                courseKey = course.key,
                                courseName = course.name,
                                chapterTitle = ln.chapterTitle,
                                lessonKey = ln.key,
                                lessonName = ln.name,
                                lessonUrl = ln.url,
                                tab = tab,
                                index = GetInt(rd, "index", ri),
                                slot = GetInt(rd, "slot", ri + 1),
                                videoKey = GetStr(rd, "videoKey", ""),
                                kind = GetStr(rd, "kind", "other"),
                                state = GetStr(rd, "state", "review"),
                                name = GetStr(rd, "name", "任务点"),
                                status = GetStr(rd, "status", "待处理")
                            };
                            ln.tasks.Add(task);
                            allTasks.Add(task);
                        }
                    }
                    PushState();
                }

                course.status = "已检查";
                progressVal = ci + 1;
                PushState();
            }
        }

        private static void AddLessonToCourse(CourseNode course, LessonNode ln)
        {
            var grp = course.chapters.FirstOrDefault(g => g.title == ln.chapterTitle);
            if (grp == null)
            {
                grp = new ChapterGroup { title = ln.chapterTitle };
                course.chapters.Add(grp);
            }
            grp.lessons.Add(ln);
        }

        private async Task<bool> NavigateToLessonAsync(LessonNode ln, bool alreadyInStudy, CancellationToken ct)
        {
            // 1) Always prefer native click (either from chapter list toOld(...) OR from study sidebar getTeacherAjax(...))
            var sw = await WaitFramesAsync(scanView, scanFrames, ChaoxingScripts.SwitchSection(ln.key), 6, ct);
            if (sw != null && GetStr(sw.Item2, "mode", "") != "challenge")
            {
                await Task.Delay(alreadyInStudy ? 700 : 1200, ct);
                var chk = await WaitCardsReadyAsync(ln.key, 0, ct);
                if (chk != null) return true;
            }
            // 2) Fallback: navigate directly only if we already captured a genuine study URL
            if (!string.IsNullOrEmpty(ln.url) && IsSafeChaoxingUrl(ln.url) && ln.url.IndexOf("studentstudy", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                scanFrames.Clear();
                scanView.CoreWebView2.Navigate(ln.url);
                await Task.Delay(1000, ct);
                var chk = await WaitCardsReadyAsync(ln.key, 0, ct);
                if (chk != null) return true;
            }
            return false;
        }

        private async Task<Dictionary<string, object>> WaitCardsReadyAsync(string sectionKey, int tab, CancellationToken ct)
        {
            DateTime end = DateTime.UtcNow.AddSeconds(9);
            while (DateTime.UtcNow < end)
            {
                ct.ThrowIfCancellationRequested();
                var res = await EvalTopAsync(scanView, ChaoxingScripts.ScanCards(sectionKey, tab));
                if (res != null && GetBool(res, "ok", false))
                {
                    if (GetStr(res, "mode", "") == "switching-tab")
                    {
                        await Task.Delay(600, ct);
                        continue;
                    }
                    return res;
                }
                await Task.Delay(350, ct);
            }
            return null;
        }

        // Strict 4-tier execution order: within each lesson, videos first, then work/survey/discussion/vote
        private async Task ExecuteAllPendingTasksAsync(CancellationToken ct)
        {
            var ordered = new List<TaskItem>();
            for (int ci = 0; ci < courses.Count; ci++)
            {
                var c = courses[ci];
                for (int gi = 0; gi < c.chapters.Count; gi++)
                {
                    var grp = c.chapters[gi];
                    for (int li = 0; li < grp.lessons.Count; li++)
                    {
                        var ls = grp.lessons[li];
                        ordered.AddRange(ls.tasks.Where(t => t.state != "done" && t.kind == "video"));
                        ordered.AddRange(ls.tasks.Where(t => t.state != "done" && t.kind != "video"));
                    }
                }
                ordered.AddRange(c.standaloneWorks.Where(t => t.state != "done"));
            }

            if (ordered.Count == 0) return;
            progressMax = ordered.Count;
            progressVal = 0;

            for (int i = 0; i < ordered.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var t = ordered[i];
                if (t.kind == "video" && !config.autoPlay) continue;
                if (t.kind != "video" && !config.autoWork) continue;
                if (t.kind == "vote" && !config.autoVote)
                {
                    t.status = "未勾选「允许自动投票」，已跳过";
                    PushState();
                    continue;
                }

                progressVal = i;
                try
                {
                    await ExecuteSingleTaskAsync(t, ct);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    t.status = "跳过：" + ex.Message;
                    PushState();
                }
                progressVal = i + 1;
                PushState();
            }
        }

        private async Task ExecuteSingleTaskAsync(TaskItem t, CancellationToken ct)
        {
            activeTaskId = t.id;
            SetStatus("run", "正在处理：" + t.lessonName + " · " + t.name, t.courseName + " ▸ " + t.chapterTitle);

            if (t.kind == "video")
            {
                await PlayVideoTaskAsync(t, ct);
            }
            else if (t.kind == "discussion")
            {
                await SolveDiscussionTaskAsync(t, ct);
            }
            else if (t.kind == "work" || t.kind == "survey" || t.kind == "vote")
            {
                await SolveFormTaskAsync(t, ct);
            }
            else
            {
                t.status = "暂需手动核对";
            }
            PushState();
        }

        private async Task PlayVideoTaskAsync(TaskItem t, CancellationToken ct)
        {
            rightTabs.SelectedIndex = 0;
            bool ok = await EnsureTaskSectionOpenAsync(t, ct);
            if (!ok) { t.status = "未能打开视频所在小节"; return; }

            bool firstStart = true;
            DateTime lastMove = DateTime.UtcNow;
            int lastPos = -1;
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                var res = await EvalTopAsync(scanView, ChaoxingScripts.ControlVideo(t.lessonKey, t.tab, t.slot, firstStart, config.muted, config.playbackRate));
                firstStart = false;
                if (res != null && GetBool(res, "ok", false))
                {
                    string mode = GetStr(res, "mode", "");
                    bool done = GetBool(res, "done", false);
                    int pos = GetInt(res, "position", 0);
                    int dur = GetInt(res, "duration", 0);
                    if (done || mode == "confirmed")
                    {
                        t.state = "done";
                        t.status = "学习通已确认看完";
                        return;
                    }
                    if (mode == "challenge")
                    {
                        t.status = "遇到视频验证或随堂弹窗，已暂停并跳过";
                        return;
                    }
                    if (mode == "ended")
                    {
                        await Task.Delay(3000, ct);
                        var chk = await EvalTopAsync(scanView, ChaoxingScripts.ControlVideo(t.lessonKey, t.tab, t.slot, false, config.muted, config.playbackRate));
                        t.state = (chk != null && GetBool(chk, "done", false)) ? "done" : "review";
                        t.status = t.state == "done" ? "学习通已确认看完" : "已播完，待核对完成标记";
                        return;
                    }
                    if (pos != lastPos) { lastPos = pos; lastMove = DateTime.UtcNow; }
                    t.status = "播放中 " + (pos / 60).ToString("00") + ":" + (pos % 60).ToString("00") + " / " + (dur / 60).ToString("00") + ":" + (dur % 60).ToString("00");
                    SetStatus("run", "连播中：" + t.lessonName + " · " + t.name, t.status);
                    if ((DateTime.UtcNow - lastMove).TotalSeconds > 45)
                    {
                        firstStart = true;
                        lastMove = DateTime.UtcNow;
                    }
                }
                await Task.Delay(1500, ct);
            }
        }

        private async Task SolveDiscussionTaskAsync(TaskItem t, CancellationToken ct)
        {
            rightTabs.SelectedIndex = 0;
            bool ok = await EnsureTaskSectionOpenAsync(t, ct);
            if (!ok) { t.status = "未能打开讨论所在小节"; return; }

            // Step 1: Check if editor is already visible in scanView frames
            var targetView = scanView;
            var targetFrames = scanFrames;
            var found = await EvalAllFramesAsync(scanView, scanFrames, ChaoxingScripts.DiscussionAction("read", ""));

            // Step 2: If not, click the discussion preview card inside insertbbs iframe!
            if (found == null)
            {
                lastPopupUrl = "";
                t.status = "正在点开讨论卡片…";
                PushState();
                var clicked = await EvalAllFramesAsync(scanView, scanFrames, ChaoxingScripts.ClickCardEntry("discussion"));
                if (clicked != null && GetStr(clicked.Item2, "mode", "") == "url")
                {
                    string u = GetStr(clicked.Item2, "url", "");
                    if (IsSafeChaoxingUrl(u))
                    {
                        lastPopupUrl = u;
                        taskFrames.Clear();
                        taskView.CoreWebView2.Navigate(u);
                    }
                }

                // Wait up to 12 seconds; if sidebar 讨论(N) opens with a list (查看更多评论), click into the topic!
                bool triedSidebar = false;
                DateTime deadline = DateTime.UtcNow.AddSeconds(12);
                DateTime sidebarAfter = DateTime.UtcNow.AddSeconds(3);
                while (DateTime.UtcNow < deadline && found == null)
                {
                    ct.ThrowIfCancellationRequested();
                    if (!string.IsNullOrEmpty(lastPopupUrl))
                    {
                        rightTabs.SelectedIndex = 1;
                        found = await EvalAllFramesAsync(taskView, taskFrames, ChaoxingScripts.DiscussionAction("read", ""));
                        if (found != null) { targetView = taskView; targetFrames = taskFrames; break; }
                    }
                    found = await EvalAllFramesAsync(scanView, scanFrames, ChaoxingScripts.DiscussionAction("read", ""));
                    if (found != null) { targetView = scanView; targetFrames = scanFrames; break; }

                    if (!triedSidebar && DateTime.UtcNow > sidebarAfter)
                    {
                        triedSidebar = true;
                        var sb = await EvalAllFramesAsync(scanView, scanFrames, ChaoxingScripts.OpenSidebarDiscussion);
                        if (sb != null)
                        {
                            await Task.Delay(900, ct);
                            if (GetStr(sb.Item2, "mode", "") == "clicked-tab")
                            {
                                await EvalAllFramesAsync(scanView, scanFrames, ChaoxingScripts.OpenSidebarDiscussion);
                                await Task.Delay(900, ct);
                            }
                        }
                    }
                    await Task.Delay(500, ct);
                }
            }

            if (found == null)
            {
                t.status = "未读到讨论回复框，已跳过（可点「打开」查看）";
                return;
            }

            if (GetBool(found.Item2, "already", false))
            {
                t.state = "done";
                t.status = "检测到已有回复记录";
                return;
            }

            string dTitle = GetStr(found.Item2, "title", t.name);
            string dBody = GetStr(found.Item2, "body", "");
            t.status = "正在用 " + config.modelProvider + " 生成大众向讨论回复…";
            PushState();

            string reply = await DeepSeekClient.GenerateDiscussionReplyAsync(config.modelProvider, t.courseName, dTitle, dBody, ct);
            if (string.IsNullOrWhiteSpace(reply))
            {
                t.status = "模型未生成有效回复";
                return;
            }
            t.preview = reply;

            var filled = await EvalOnFrameAsync(targetView, found.Item1, ChaoxingScripts.DiscussionAction("fill", reply));
            if (filled == null || !GetBool(filled, "filled", false))
            {
                t.status = "未能填入回复框";
                return;
            }

            if (config.autoSubmit)
            {
                await Task.Delay(500, ct);
                var sub = await EvalOnFrameAsync(targetView, found.Item1, ChaoxingScripts.DiscussionAction("submit", ""));
                if (sub != null && GetBool(sub, "submitted", false))
                {
                    await Task.Delay(1200, ct);
                    t.state = "done";
                    t.status = "已自动发表讨论回复";
                }
                else
                {
                    t.status = "已填入回复草稿，未找到发表按钮";
                }
            }
            else
            {
                t.status = "已填入回复草稿（未勾选自动发表）";
            }
        }

        private async Task SolveFormTaskAsync(TaskItem t, CancellationToken ct)
        {
            WebView2 targetView = scanView;
            HashSet<CoreWebView2Frame> targetFrames = scanFrames;

            if (!string.IsNullOrEmpty(t.url) && string.IsNullOrEmpty(t.lessonKey))
            {
                // Standalone work/survey URL
                rightTabs.SelectedIndex = 1;
                targetView = taskView;
                targetFrames = taskFrames;
                taskFrames.Clear();
                taskView.CoreWebView2.Navigate(t.url);
                await Task.Delay(1000, ct);
            }
            else
            {
                rightTabs.SelectedIndex = 0;
                bool ok = await EnsureTaskSectionOpenAsync(t, ct);
                if (!ok) { t.status = "未能打开任务所在小节"; return; }
            }

            // Try reading form directly in current view
            var found = await EvalAllFramesAsync(targetView, targetFrames, ChaoxingScripts.UniversalFormAction("read", "", "[]"));

            // If not found yet (e.g., 问卷/投票 preview card like 8.1 网络自画像!), click card and listen for taskView popup or in-page form!
            if (found == null && targetView == scanView)
            {
                lastPopupUrl = "";
                t.status = "正在进入问卷/测验页面…";
                PushState();
                var clicked = await EvalAllFramesAsync(scanView, scanFrames, ChaoxingScripts.ClickCardEntry(t.kind));
                if (clicked != null && GetStr(clicked.Item2, "mode", "") == "url")
                {
                    string u = GetStr(clicked.Item2, "url", "");
                    if (IsSafeChaoxingUrl(u))
                    {
                        lastPopupUrl = u;
                        taskFrames.Clear();
                        taskView.CoreWebView2.Navigate(u);
                    }
                }

                DateTime deadline = DateTime.UtcNow.AddSeconds(12);
                while (DateTime.UtcNow < deadline && found == null)
                {
                    ct.ThrowIfCancellationRequested();
                    if (!string.IsNullOrEmpty(lastPopupUrl))
                    {
                        rightTabs.SelectedIndex = 1;
                        found = await EvalAllFramesAsync(taskView, taskFrames, ChaoxingScripts.UniversalFormAction("read", "", "[]"));
                        if (found != null) { targetView = taskView; targetFrames = taskFrames; break; }
                    }
                    found = await EvalAllFramesAsync(scanView, scanFrames, ChaoxingScripts.UniversalFormAction("read", "", "[]"));
                    if (found != null) { targetView = scanView; targetFrames = scanFrames; break; }
                    await Task.Delay(500, ct);
                }
            }

            if (found == null)
            {
                t.status = "未识别到表单题目，已跳过";
                return;
            }

            string st = GetStr(found.Item2, "state", "");
            if (st == "done")
            {
                t.state = "done";
                t.status = "学习通已确认提交";
                return;
            }
            if (st == "challenge")
            {
                t.status = "页面要求验证码/人机验证，已跳过";
                return;
            }

            bool isSurvey = GetBool(found.Item2, "isSurvey", false) || t.kind == "survey" || t.kind == "vote";
            var rawItems = found.Item2.ContainsKey("items") ? found.Item2["items"] as object[] : null;
            if (rawItems == null || rawItems.Length == 0)
            {
                t.status = "未读到题目列表";
                return;
            }

            int solved = 0;
            var previews = new List<string>();
            for (int i = 0; i < rawItems.Length; i++)
            {
                ct.ThrowIfCancellationRequested();
                var d = rawItems[i] as Dictionary<string, object>;
                if (d == null) continue;
                var q = new SurveyQuestionDto
                {
                    id = GetStr(d, "id", "q-" + i),
                    number = GetInt(d, "number", i + 1),
                    kind = GetStr(d, "kind", "text"),
                    question = GetStr(d, "question", ""),
                    fields = GetInt(d, "fields", 1),
                    filled = GetBool(d, "filled", false),
                    subjective = GetBool(d, "subjective", isSurvey)
                };
                var optArr = d.ContainsKey("options") ? d["options"] as object[] : null;
                if (optArr != null)
                {
                    for (int oi = 0; oi < optArr.Length; oi++)
                    {
                        var od = optArr[oi] as Dictionary<string, object>;
                        if (od == null) continue;
                        q.options.Add(new SurveyOptionDto { key = GetStr(od, "key", ""), text = GetStr(od, "text", "") });
                    }
                }

                if (q.filled) { solved++; continue; }

                t.status = "正在作答第 " + q.number + "/" + rawItems.Length + " 题…";
                PushState();

                var answers = await DeepSeekClient.SolveQuestionAsync(config.modelProvider, t.courseName, q, isSurvey, ct);
                if (answers.Count == 0) continue;

                var fillRes = await EvalOnFrameAsync(targetView, found.Item1, ChaoxingScripts.UniversalFormAction("fill", q.id, json.Serialize(answers)));
                if (fillRes != null && GetBool(fillRes, "filled", false))
                {
                    solved++;
                    previews.Add(q.number + ":" + string.Join("/", answers.ToArray()));
                }
            }

            t.preview = string.Join("；", previews.ToArray());
            bool allowSubmit = t.kind == "work" ? config.autoSubmitHomework
                : t.kind == "vote" ? config.autoVote
                : config.autoSubmit;
            if (solved >= rawItems.Length && allowSubmit)
            {
                await Task.Delay(500, ct);
                var subRes = await EvalOnFrameAsync(targetView, found.Item1, ChaoxingScripts.UniversalFormAction("submit", "", "[]"));
                if (subRes != null && GetBool(subRes, "submitted", false))
                {
                    await Task.Delay(800, ct);
                    await EvalOnFrameAsync(targetView, found.Item1, ChaoxingScripts.UniversalFormAction("confirm", "", "[]"));
                    await Task.Delay(1200, ct);
                    t.state = "done";
                    t.status = "已完成并自动提交（" + solved + "/" + rawItems.Length + " 题）";
                }
                else
                {
                    t.status = "已填完 " + solved + "/" + rawItems.Length + " 题，未找到提交按钮";
                }
            }
            else
            {
                t.status = "已填写 " + solved + "/" + rawItems.Length + " 题，请核对";
            }
        }

        private async Task<bool> EnsureTaskSectionOpenAsync(TaskItem t, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(t.lessonKey)) return false;
            var quick = await WaitCardsReadyAsync(t.lessonKey, t.tab, ct);
            if (quick != null) return true;

            var ln = new LessonNode { key = t.lessonKey, name = t.lessonName, url = t.lessonUrl };
            bool ok = await NavigateToLessonAsync(ln, true, ct);
            if (!ok) return false;
            if (t.tab > 0) await WaitCardsReadyAsync(t.lessonKey, t.tab, ct);
            return true;
        }

        private static string GetStr(Dictionary<string, object> d, string k, string def)
        {
            if (d == null || !d.ContainsKey(k) || d[k] == null) return def;
            return Convert.ToString(d[k]);
        }

        private static bool GetBool(Dictionary<string, object> d, string k, bool def)
        {
            if (d == null || !d.ContainsKey(k) || d[k] == null) return def;
            try { return Convert.ToBoolean(d[k]); } catch { return def; }
        }

        private static int GetInt(Dictionary<string, object> d, string k, int def)
        {
            if (d == null || !d.ContainsKey(k) || d[k] == null) return def;
            try { return Convert.ToInt32(d[k]); } catch { return def; }
        }

        private static double GetDouble(Dictionary<string, object> d, string k, double def)
        {
            if (d == null || !d.ContainsKey(k) || d[k] == null) return def;
            try { return Convert.ToDouble(d[k]); } catch { return def; }
        }
    }
}
