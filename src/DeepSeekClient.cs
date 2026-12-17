using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Keban
{
    public class DeepSeekSettings
    {
        public string Key { get; set; }
        public decimal Limit { get; set; }
    }

    public class DeepSeekClient
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };
        private static readonly HttpClient Http = CreateHttpClient();

        private static HttpClient CreateHttpClient()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            var client = new HttpClient();
            client.Timeout = TimeSpan.FromSeconds(75);
            return client;
        }

        public static string SettingsPath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Keban");
                return Path.Combine(dir, "deepseek-v1.dat");
            }
        }

        public static DeepSeekSettings LoadSettings()
        {
            try
            {
                string path = SettingsPath;
                if (!File.Exists(path)) return new DeepSeekSettings();
                byte[] encrypted = File.ReadAllBytes(path);
                if (encrypted.Length == 0 || encrypted.Length > 8192) return new DeepSeekSettings();
                byte[] plain = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
                try
                {
                    string text = Encoding.UTF8.GetString(plain);
                    var s = Json.Deserialize<DeepSeekSettings>(text);
                    return s ?? new DeepSeekSettings();
                }
                finally
                {
                    Array.Clear(plain, 0, plain.Length);
                }
            }
            catch
            {
                return new DeepSeekSettings();
            }
        }

        public static void SaveSettings(DeepSeekSettings s)
        {
            string path = SettingsPath;
            string dir = Path.GetDirectoryName(path);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string json = Json.Serialize(s);
            byte[] plain = Encoding.UTF8.GetBytes(json);
            byte[] enc = ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser);
            Array.Clear(plain, 0, plain.Length);
            File.WriteAllBytes(path, enc);
        }

        public static string ResolveApiKey()
        {
            var s = LoadSettings();
            if (!string.IsNullOrWhiteSpace(s.Key)) return s.Key.Trim();
            string env = Environment.GetEnvironmentVariable("DEEPSEEK_API_KEY");
            return string.IsNullOrWhiteSpace(env) ? "" : env.Trim();
        }

        public static async Task<string> QueryBalanceAsync(CancellationToken ct)
        {
            string key = ResolveApiKey();
            if (string.IsNullOrEmpty(key)) return "未配置 DeepSeek Key";
            try
            {
                using (var req = new HttpRequestMessage(HttpMethod.Get, "https://api.deepseek.com/user/balance"))
                {
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
                    using (var resp = await Http.SendAsync(req, ct))
                    {
                        string body = await resp.Content.ReadAsStringAsync();
                        if (!resp.IsSuccessStatusCode) return "余额查询失败 (HTTP " + (int)resp.StatusCode + ")";
                        var obj = Json.DeserializeObject(body) as Dictionary<string, object>;
                        if (obj == null || !obj.ContainsKey("balance_infos")) return "余额数据不完整";
                        var infos = obj["balance_infos"] as object[];
                        if (infos == null || infos.Length == 0) return "余额 0.00 元";
                        var parts = new List<string>();
                        for (int i = 0; i < infos.Length; i++)
                        {
                            var info = infos[i] as Dictionary<string, object>;
                            if (info == null) continue;
                            string cur = Convert.ToString(info.ContainsKey("currency") ? info["currency"] : "CNY");
                            string bal = Convert.ToString(info.ContainsKey("total_balance") ? info["total_balance"] : "0.00");
                            string unit = cur == "USD" ? " 美元" : " 元";
                            parts.Add("余额 " + bal + unit);
                        }
                        return parts.Count > 0 ? string.Join(" / ", parts.ToArray()) : "余额 0.00 元";
                    }
                }
            }
            catch (Exception ex)
            {
                return "余额查询失败: " + ex.Message;
            }
        }

        public static bool ShowConfigDialog(IWin32Window owner)
        {
            var current = LoadSettings();
            using (var form = new Form())
            {
                form.Text = "课伴 14.0 · DeepSeek 设置";
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.StartPosition = FormStartPosition.CenterParent;
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.ClientSize = new Size(440, 190);
                form.Font = new Font("Microsoft YaHei UI", 9.5f);

                var lbl = new Label { Left = 16, Top = 16, Width = 408, Text = "DeepSeek API Key（加密保存在本机当前用户目录，留空保留原密钥）：" };
                var txt = new TextBox { Left = 16, Top = 42, Width = 408, UseSystemPasswordChar = true };
                var hint = new Label
                {
                    Left = 16,
                    Top = 74,
                    Width = 408,
                    ForeColor = Color.DimGray,
                    Text = string.IsNullOrEmpty(current.Key) ? "当前尚未保存密钥。" : "已加密保存密钥（尾号 " + (current.Key.Length > 4 ? current.Key.Substring(current.Key.Length - 4) : "****") + "）。"
                };

                var btnSave = new Button { Text = "保存", Left = 248, Top = 138, Width = 84, Height = 32, DialogResult = DialogResult.OK };
                var btnCancel = new Button { Text = "取消", Left = 340, Top = 138, Width = 84, Height = 32, DialogResult = DialogResult.Cancel };
                form.Controls.AddRange(new Control[] { lbl, txt, hint, btnSave, btnCancel });
                form.AcceptButton = btnSave;
                form.CancelButton = btnCancel;

                if (form.ShowDialog(owner) == DialogResult.OK)
                {
                    string entered = (txt.Text ?? "").Trim();
                    if (!string.IsNullOrEmpty(entered))
                    {
                        current.Key = entered;
                        SaveSettings(current);
                    }
                    return true;
                }
                return false;
            }
        }

        private static async Task<string> ChatAsync(string provider, string systemPrompt, string userPrompt, bool expectJson, CancellationToken ct)
        {
            if (provider == "ollama")
            {
                var payload = new Dictionary<string, object>
                {
                    { "model", "qwen2.5vl:7b" },
                    { "stream", false },
                    { "messages", new object[] {
                        new Dictionary<string, object> { { "role", "system" }, { "content", systemPrompt } },
                        new Dictionary<string, object> { { "role", "user" }, { "content", userPrompt } }
                    }},
                    { "options", new Dictionary<string, object> { { "temperature", 0.3 } } }
                };
                if (expectJson) payload["format"] = "json";
                using (var content = new StringContent(Json.Serialize(payload), Encoding.UTF8, "application/json"))
                using (var resp = await Http.PostAsync("http://127.0.0.1:11434/api/chat", content, ct))
                {
                    string body = await resp.Content.ReadAsStringAsync();
                    if (!resp.IsSuccessStatusCode) throw new Exception("Ollama 请求失败: HTTP " + (int)resp.StatusCode);
                    var obj = Json.DeserializeObject(body) as Dictionary<string, object>;
                    var msg = obj != null && obj.ContainsKey("message") ? obj["message"] as Dictionary<string, object> : null;
                    return msg != null && msg.ContainsKey("content") ? Convert.ToString(msg["content"]).Trim() : "";
                }
            }
            else
            {
                string key = ResolveApiKey();
                if (string.IsNullOrEmpty(key)) throw new Exception("请先在「DeepSeek 设置」中填写 API Key");
                var payload = new Dictionary<string, object>
                {
                    { "model", "deepseek-chat" },
                    { "stream", false },
                    { "temperature", 0.3 },
                    { "messages", new object[] {
                        new Dictionary<string, object> { { "role", "system" }, { "content", systemPrompt } },
                        new Dictionary<string, object> { { "role", "user" }, { "content", userPrompt } }
                    }}
                };
                if (expectJson)
                {
                    payload["response_format"] = new Dictionary<string, object> { { "type", "json_object" } };
                }
                using (var req = new HttpRequestMessage(HttpMethod.Post, "https://api.deepseek.com/chat/completions"))
                {
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
                    req.Content = new StringContent(Json.Serialize(payload), Encoding.UTF8, "application/json");
                    using (var resp = await Http.SendAsync(req, ct))
                    {
                        string body = await resp.Content.ReadAsStringAsync();
                        if (!resp.IsSuccessStatusCode) throw new Exception("DeepSeek 请求失败 (HTTP " + (int)resp.StatusCode + ")");
                        var obj = Json.DeserializeObject(body) as Dictionary<string, object>;
                        var choices = obj != null && obj.ContainsKey("choices") ? obj["choices"] as object[] : null;
                        if (choices == null || choices.Length == 0) throw new Exception("DeepSeek 未返回内容");
                        var first = choices[0] as Dictionary<string, object>;
                        var msg = first != null && first.ContainsKey("message") ? first["message"] as Dictionary<string, object> : null;
                        return msg != null && msg.ContainsKey("content") ? Convert.ToString(msg["content"]).Trim() : "";
                    }
                }
            }
        }

        public static async Task<List<string>> SolveQuestionAsync(string provider, string courseName, SurveyQuestionDto q, bool isSurvey, CancellationToken ct)
        {
            bool subjective = isSurvey || q.subjective || Regex.IsMatch(q.question ?? "",
                "你每天|你平时|你认为|你觉得|你会选择|你的想法|印象最深刻|昨晚|个人习惯|满意度|评价|是否愿意|想找什么样|你的看法|谈谈你|结合自身|结合你的|成长经历");

            string sys = subjective
                ? "你是大学生学习助手。本题是主观调研、个人习惯或课堂互动题，没有唯一标准答案。请站在普通中国大学生最常见、积极自然的大众普遍角度直接作答，切勿回答不确定、无法判断或问号。严格按指定 JSON 格式输出，不要输出任何额外说明或 Markdown。"
                : "你是熟悉中国高校课程教材的解题助手。请准确分析题目并按指定 JSON 格式输出答案，不要输出额外说明或 Markdown。";

            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(courseName)) sb.AppendLine("课程：" + courseName);
            sb.AppendLine("题型：" + q.kind);
            sb.AppendLine("题目：" + q.question);

            if (q.kind == "single" || q.kind == "judge" || q.kind == "multi")
            {
                sb.AppendLine("选项：");
                for (int i = 0; i < q.options.Count; i++)
                {
                    sb.AppendLine(q.options[i].key + ". " + q.options[i].text);
                }
                if (q.kind == "multi")
                    sb.AppendLine("请输出 JSON：{\"answers\":[\"A\",\"B\"]}，至少选择符合题意的选项字母。");
                else
                    sb.AppendLine("请输出 JSON：{\"answers\":[\"A\"]}，只选择一个最合适的选项大写字母。");
            }
            else if (q.kind == "blank")
            {
                int cnt = Math.Max(1, q.fields);
                sb.AppendLine("共 " + cnt + " 个空，请按顺序输出 JSON：{\"answers\":[\"第一空\", ...]}，数组长度必须等于 " + cnt + "。");
            }
            else
            {
                sb.AppendLine("请输出 JSON：{\"answers\":[\"简洁自然的中文回答（2~3句，约40~100字）\"]}。");
            }

            string raw = await ChatAsync(provider, sys, sb.ToString(), true, ct);
            var parsed = ExtractAnswers(raw, q);
            return parsed;
        }

        public static async Task<string> GenerateDiscussionReplyAsync(string provider, string courseName, string topicTitle, string topicBody, CancellationToken ct)
        {
            string sys = "你是中国高校在校大学生，正在回复学习通课程的课堂讨论题。请站在普通大学生大众普遍、积极真诚的角度，用自然口语化但不失规范的中文写 2~3 句具体回复（约 50~120 字）。直接输出正文，不要标题、不要引号、不要 Markdown，不要拒绝回答。";
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(courseName)) sb.AppendLine("课程：" + courseName);
            if (!string.IsNullOrEmpty(topicTitle)) sb.AppendLine("讨论标题：" + topicTitle);
            if (!string.IsNullOrEmpty(topicBody)) sb.AppendLine("讨论内容：" + topicBody);
            string reply = await ChatAsync(provider, sys, sb.ToString(), false, ct);
            reply = Regex.Replace(reply ?? "", @"^```[a-z]*\s*|\s*```$", "", RegexOptions.IgnoreCase).Trim();
            return reply;
        }

        private static List<string> ExtractAnswers(string raw, SurveyQuestionDto q)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(raw)) return list;
            string cleaned = Regex.Replace(raw, @"^```(?:json)?\s*|\s*```$", "", RegexOptions.IgnoreCase).Trim();
            try
            {
                int brace = cleaned.IndexOf('{');
                int end = cleaned.LastIndexOf('}');
                if (brace >= 0 && end > brace)
                {
                    var obj = Json.DeserializeObject(cleaned.Substring(brace, end - brace + 1)) as Dictionary<string, object>;
                    if (obj != null)
                    {
                        if (obj.ContainsKey("answers"))
                        {
                            var arr = obj["answers"] as object[];
                            if (arr != null)
                            {
                                for (int i = 0; i < arr.Length; i++)
                                {
                                    string v = Convert.ToString(arr[i] ?? "").Trim();
                                    if (!string.IsNullOrEmpty(v)) list.Add(v);
                                }
                            }
                            else
                            {
                                string s = Convert.ToString(obj["answers"] ?? "").Trim();
                                if (!string.IsNullOrEmpty(s)) list.Add(s);
                            }
                        }
                        else if (obj.ContainsKey("answer"))
                        {
                            string s = Convert.ToString(obj["answer"] ?? "").Trim();
                            if (!string.IsNullOrEmpty(s)) list.Add(s);
                        }
                    }
                }
            }
            catch { }

            if (q.kind == "single" || q.kind == "judge" || q.kind == "multi")
            {
                var letters = new List<string>();
                string joined = list.Count > 0 ? string.Join("", list.ToArray()) : cleaned;
                var matches = Regex.Matches(joined.ToUpperInvariant(), @"[A-Z]");
                var validKeys = new HashSet<string>();
                for (int i = 0; i < q.options.Count; i++) validKeys.Add(q.options[i].key.ToUpperInvariant());
                for (int i = 0; i < matches.Count; i++)
                {
                    string ch = matches[i].Value;
                    if (validKeys.Contains(ch) && !letters.Contains(ch)) letters.Add(ch);
                }
                if (q.kind != "multi" && letters.Count > 1) return new List<string> { letters[0] };
                if (letters.Count > 0) return letters;
                // fallback to first/middle option for subjective single-choice
                if (q.options.Count > 0) return new List<string> { q.options[q.options.Count >= 3 ? 1 : 0].key };
            }
            else if (list.Count == 0 && !string.IsNullOrWhiteSpace(cleaned))
            {
                list.Add(cleaned);
            }
            return list;
        }
    }
}
