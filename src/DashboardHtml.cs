using System;

namespace Keban
{
    public static class DashboardHtml
    {
        public const string Content = @"<!doctype html>
<html lang=""zh-CN"">
<head>
<meta charset=""utf-8"">
<title>课伴 14.0</title>
<style>
  :root {
    --bg: #f6f8fa;
    --card: #ffffff;
    --border: #cbd5e1;
    --text: #0f172a;
    --muted: #475569;
    --accent: #0f766e;
    --accent-bg: #f0fdfa;
    --warn: #d97706;
    --warn-bg: #fffbeb;
    --err: #dc2626;
    --ok: #15803d;
    --ok-bg: #f0fdf4;
    --blue: #2563eb;
    --blue-bg: #eff6ff;
    --purple: #7c3aed;
    --purple-bg: #f5f3ff;
  }
  * { box-sizing: border-box; }
  body {
    margin: 0; padding: 14px;
    font-family: 'Microsoft YaHei UI', 'Segoe UI', system-ui, sans-serif;
    font-size: 13.5px; line-height: 1.5; color: var(--text); background: var(--bg);
    -webkit-font-smoothing: antialiased;
    text-rendering: optimizeLegibility;
  }
  .panel {
    background: var(--card); border: 1px solid var(--border);
    border-radius: 12px; padding: 14px 16px; margin-bottom: 12px;
    box-shadow: 0 1px 2px rgba(15,23,42,.04);
  }
  .row { display: flex; align-items: center; justify-content: space-between; gap: 10px; flex-wrap: wrap; }
  .line { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; }
  .dot { width: 10px; height: 10px; border-radius: 50%; background: var(--accent); display: inline-block; flex: none; }
  .dot.busy { background: #2563eb; box-shadow: 0 0 0 3px #dbeafe; }
  .dot.ok { background: var(--ok); box-shadow: 0 0 0 3px #dcfce7; }
  .dot.warn { background: var(--warn); }
  .dot.err { background: var(--err); }
  .title { font-size: 15.5px; font-weight: 700; }
  .sub { color: var(--muted); font-size: 12.5px; margin-top: 4px; }
  progress { width: 100%; height: 8px; border-radius: 6px; margin: 10px 0 8px; accent-color: var(--accent); }
  button {
    border: 1px solid var(--border); background: #fff; color: var(--text);
    border-radius: 7px; padding: 5px 11px; font-size: 12.5px; cursor: pointer;
    font-family: inherit; transition: .12s;
  }
  button:hover:not(:disabled) { border-color: var(--accent); color: var(--accent); background: var(--accent-bg); }
  button.primary { background: var(--accent); border-color: var(--accent); color: #fff; font-weight: 600; }
  button.primary:hover:not(:disabled) { background: #115e59; color: #fff; }
  button.danger { border-color: #fecaca; color: var(--err); background: #fef2f2; }
  button:disabled { opacity: .45; cursor: not-allowed; }
  select {
    border: 1px solid var(--border); border-radius: 6px; padding: 3px 6px;
    font-size: 12.5px; font-family: inherit; background: #fff;
  }
  label { display: inline-flex; align-items: center; gap: 4px; cursor: pointer; user-select: none; font-size: 12.5px; }
  .cfg { display: flex; flex-wrap: wrap; gap: 10px 14px; margin-top: 8px; padding-top: 8px; border-top: 1px dashed var(--border); }
  .tabs { display: flex; gap: 6px; flex-wrap: wrap; margin-bottom: 10px; }
  .tab { padding: 5px 10px; border-radius: 999px; font-size: 12px; background: #fff; border: 1px solid var(--border); }
  .tab.active { background: var(--accent-bg); border-color: var(--accent); color: var(--accent); font-weight: 600; }
  .tab b { margin-left: 4px; }

  /* 4-tier tree styles */
  details.course {
    background: #fff; border: 1px solid var(--border); border-radius: 10px;
    margin-bottom: 8px; overflow: hidden;
  }
  details.course > summary {
    padding: 10px 12px; cursor: pointer; font-weight: 700; font-size: 13.5px;
    display: flex; align-items: center; justify-content: space-between;
    background: #f8fafc; border-bottom: 1px solid var(--border); list-style: none;
  }
  details.course > summary::-webkit-details-marker { display: none; }
  .course-body { padding: 8px 12px 10px; }
  .chapter-block { margin-bottom: 8px; }
  .chapter-title {
    font-size: 12px; font-weight: 700; color: var(--muted);
    padding: 4px 8px; background: #f1f5f9; border-radius: 6px; margin-bottom: 6px;
  }
  .lesson-block {
    margin-left: 10px; padding-left: 10px; border-left: 2px solid #cbd5e1; margin-bottom: 8px;
  }
  .lesson-title { font-size: 12.5px; font-weight: 600; color: #334155; margin-bottom: 4px; }
  .task-row {
    display: flex; align-items: center; justify-content: space-between; gap: 8px;
    padding: 6px 8px; border: 1px solid #eef2f7; border-radius: 8px;
    background: #fafcff; margin-bottom: 4px;
  }
  .task-row.active { border-color: var(--accent); background: var(--accent-bg); }
  .task-info { min-width: 0; flex: 1; }
  .task-name { font-weight: 600; font-size: 12.5px; }
  .task-meta { font-size: 11.5px; color: var(--muted); margin-top: 2px; word-break: break-all; }
  .pill {
    font-size: 11px; font-weight: 700; padding: 2px 7px; border-radius: 999px; flex: none;
  }
  .pill.video { background: var(--blue-bg); color: var(--blue); }
  .pill.work { background: var(--warn-bg); color: var(--warn); }
  .pill.survey { background: var(--purple-bg); color: var(--purple); }
  .pill.discussion { background: #ecfeff; color: #0e7490; }
  .pill.vote { background: #fdf2f8; color: #be185d; }
  .pill.document { background: #f1f5f9; color: #475569; }
  .pill.done { background: var(--ok-bg); color: var(--ok); }
  .empty { text-align: center; color: var(--muted); padding: 26px 12px; }
  .badge { font-size: 11.5px; padding: 2px 8px; border-radius: 999px; background: #e2e8f0; color: #334155; font-weight: 600; }
  .badge.ok { background: var(--ok-bg); color: var(--ok); }
  .badge.todo { background: var(--warn-bg); color: var(--warn); }

  /* All-done completion screen */
  @keyframes popIn {
    from { opacity: 0; transform: translateY(6px) scale(0.98); }
    to { opacity: 1; transform: translateY(0) scale(1); }
  }
  .done-hero {
    background: linear-gradient(145deg, #ecfdf5 0%, #f0fdfa 52%, #ffffff 100%);
    border: 1px solid #86efac;
    border-radius: 14px;
    padding: 24px 20px 20px;
    text-align: center;
    box-shadow: 0 4px 16px rgba(21, 128, 61, 0.08);
    animation: popIn 0.24s ease-out;
  }
  .done-icon {
    width: 60px; height: 60px; margin: 0 auto 12px;
    border-radius: 50%;
    background: linear-gradient(135deg, #16a34a, #0f766e);
    color: #fff;
    display: flex; align-items: center; justify-content: center;
    box-shadow: 0 6px 18px rgba(22, 163, 74, 0.28);
  }
  .done-title { font-size: 20px; font-weight: 800; color: #14532d; margin: 0 0 6px; }
  .done-sub { color: #334155; font-size: 13px; margin: 0 auto 16px; max-width: 420px; }
  .done-stats {
    display: grid; grid-template-columns: repeat(3, minmax(0, 1fr));
    gap: 8px; margin-bottom: 16px;
  }
  .done-stat {
    background: rgba(255, 255, 255, 0.88);
    border: 1px solid #bbf7d0;
    border-radius: 10px;
    padding: 10px 8px;
  }
  .done-stat-val { font-size: 18px; font-weight: 800; color: #0f766e; line-height: 1.2; }
  .done-stat-lbl { font-size: 11.5px; color: var(--muted); margin-top: 3px; }
  .done-courses {
    text-align: left;
    background: rgba(255, 255, 255, 0.85);
    border: 1px solid #dcfce7;
    border-radius: 10px;
    padding: 10px 12px;
    margin-bottom: 14px;
    max-height: 220px;
    overflow-y: auto;
  }
  .done-courses-head {
    font-size: 12px; font-weight: 700; color: #166534;
    margin-bottom: 8px; display: flex; align-items: center; justify-content: space-between;
  }
  .done-course-item {
    display: flex; align-items: center; justify-content: space-between; gap: 8px;
    padding: 5px 0; border-top: 1px dashed #e2e8f0; font-size: 12.5px;
  }
  .done-course-item:first-of-type { border-top: none; }
  .done-course-name { font-weight: 600; color: var(--text); overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
  .done-time { font-size: 11.5px; color: var(--muted); margin-bottom: 14px; }
  .done-actions { display: flex; justify-content: center; gap: 10px; flex-wrap: wrap; }
  .done-banner {
    display: flex; align-items: center; justify-content: space-between; gap: 10px; flex-wrap: wrap;
    background: var(--ok-bg); border: 1px solid #86efac; color: #14532d;
    border-radius: 10px; padding: 8px 12px; margin-bottom: 10px; font-size: 12.5px; font-weight: 600;
  }
</style>
</head>
<body>
  <div class=""panel"">
    <div class=""row"">
      <div class=""line"">
        <span id=""dot"" class=""dot""></span>
        <span id=""msg"" class=""title"">等待右下角扫码登录学习通</span>
      </div>
      <div class=""line"">
        <button id=""btnScan"" class=""primary"" disabled>开始检查</button>
        <button id=""btnRun"" disabled>一键处理</button>
        <button id=""btnStop"" class=""danger"" hidden>停止</button>
      </div>
    </div>
    <div id=""detail"" class=""sub"">扫码登录后自动按「科目 → 大章 → 小节 → 视频/作业/问卷/讨论」四级结构巡检。</div>
    <progress id=""prog"" max=""1"" value=""0""></progress>

    <div class=""cfg"">
      <label><input type=""checkbox"" id=""autoPlay"" checked>自动连播视频</label>
      <label>倍速
        <select id=""rate"">
          <option value=""0"">自动最高倍速</option>
          <option value=""1"">1.0×</option>
          <option value=""1.25"">1.25×</option>
          <option value=""1.5"">1.5×</option>
          <option value=""2"">2.0×</option>
        </select>
      </label>
      <label><input type=""checkbox"" id=""muted"" checked>统一静音</label>
      <label><input type=""checkbox"" id=""autoWork"" checked>自动完成作业/问卷/讨论</label>
      <label><input type=""checkbox"" id=""autoSubmitHomework"" checked>自动交作业</label>
      <label><input type=""checkbox"" id=""autoSubmit"" checked>自动提交问卷/讨论</label>
      <label><input type=""checkbox"" id=""autoVote"" checked>允许自动投票</label>
      <label>右侧画面
        <select id=""rightZoom"">
          <option value=""0.75"">75%</option>
          <option value=""0.85"" selected>85% 完整适配</option>
          <option value=""0.9"">90%</option>
          <option value=""1"">100%</option>
        </select>
      </label>
    </div>
    <div class=""cfg"">
      <label>作答模型
        <select id=""provider"">
          <option value=""deepseek"">DeepSeek 云端</option>
          <option value=""ollama"">本机 Ollama</option>
        </select>
      </label>
      <button id=""btnKey"">DeepSeek 设置</button>
      <span id=""bal"" class=""sub"" style=""margin:0"">余额查询中…</span>
      <button id=""btnBal"">刷新余额</button>
    </div>
  </div>

  <div class=""tabs"" id=""tabs"">
    <button class=""tab active"" data-tab=""tree"">四级课程树<b id=""cTree"">0</b></button>
    <button class=""tab"" data-tab=""todo"">全部待办<b id=""cTodo"">0</b></button>
    <button class=""tab"" data-tab=""video"">视频<b id=""cVideo"">0</b></button>
    <button class=""tab"" data-tab=""work"">作业与问卷<b id=""cWork"">0</b></button>
    <button class=""tab"" data-tab=""interact"">讨论与投票<b id=""cInteract"">0</b></button>
  </div>

  <div id=""content""></div>

<script>
(() => {
  const host = window.chrome && window.chrome.webview;
  const $ = id => document.getElementById(id);
  let state = null;
  let activeTab = 'tree';
  let dismissedSeq = 0;

  function send(action, extra) {
    if (!host) return;
    host.postMessage(Object.assign({ action }, extra || {}));
  }

  $('btnScan').onclick = () => send('scan');
  $('btnRun').onclick = () => send('runAll');
  $('btnStop').onclick = () => send('stop');
  $('btnKey').onclick = () => send('configKey');
  $('btnBal').onclick = () => send('refreshBalance');

  function pushConfig() {
    send('config', {
      autoPlay: $('autoPlay').checked,
      autoWork: $('autoWork').checked,
      autoSubmitHomework: $('autoSubmitHomework').checked,
      autoSubmit: $('autoSubmit').checked,
      autoVote: $('autoVote').checked,
      muted: $('muted').checked,
      playbackRate: Number($('rate').value),
      rightZoom: Number($('rightZoom').value),
      modelProvider: $('provider').value
    });
  }
  ['autoPlay','autoWork','autoSubmitHomework','autoSubmit','autoVote','muted','rate','rightZoom','provider'].forEach(id => {
    $(id).onchange = pushConfig;
  });

  document.querySelectorAll('.tab').forEach(btn => {
    btn.onclick = () => {
      activeTab = btn.dataset.tab;
      if (state && state.doneSeq) dismissedSeq = state.doneSeq;
      document.querySelectorAll('.tab').forEach(b => b.classList.toggle('active', b === btn));
      if (state) renderBody(state);
    };
  });

  window.__viewTree = () => {
    if (state && state.doneSeq) dismissedSeq = state.doneSeq;
    activeTab = 'tree';
    document.querySelectorAll('.tab').forEach(b => b.classList.toggle('active', b.dataset.tab === 'tree'));
    if (state) renderBody(state);
  };
  window.__showDone = () => {
    dismissedSeq = 0;
    if (state) renderBody(state);
  };
  window.__rescan = () => send('scan');

  function isAllDone(d) {
    if (!d || d.phase !== 'done' || d.busy) return false;
    const courses = d.courses || [];
    const tasks = d.tasks || [];
    if (!courses.length) return false;
    if (tasks.some(t => t.state !== 'done')) return false;
    if (courses.some(c => c.status === '目录未读全')) return false;
    return true;
  }

  function renderAllDoneView(d) {
    const courses = d.courses || [];
    const tasks = d.tasks || [];
    const doneTasks = tasks.filter(t => t.state === 'done').length;
    const totalSections = courses.reduce((acc, c) => acc + (c.totalSections || 0), 0);
    const thirdVal = doneTasks > 0 ? (doneTasks + ' 项') : '0 项';
    const thirdLbl = doneTasks > 0 ? '本次已处理完成' : '当前剩余待办';
    const courseRows = courses.map(c => `<div class=""done-course-item"">
      <span class=""done-course-name"">${String(c.id).padStart(2,'0')}. ${esc(c.name)}</span>
      <span class=""badge ok"">✓ 已完成</span>
    </div>`).join('');
    return `<div class=""done-hero"">
      <div class=""done-icon"" aria-hidden=""true"">
        <svg width=""32"" height=""32"" viewBox=""0 0 24 24"" fill=""none"" stroke=""currentColor"" stroke-width=""2.6"" stroke-linecap=""round"" stroke-linejoin=""round""><path d=""M20 6 9 17l-5-5""/></svg>
      </div>
      <h2 class=""done-title"">全部作业已完成</h2>
      <p class=""done-sub"">已完成全部 ${courses.length} 门课程的巡检，所有视频、作业、问卷与讨论均已完成，当前没有任何待办事项。</p>
      <div class=""done-stats"">
        <div class=""done-stat""><div class=""done-stat-val"">${courses.length} 门</div><div class=""done-stat-lbl"">已检查科目</div></div>
        <div class=""done-stat""><div class=""done-stat-val"">${totalSections > 0 ? (totalSections + ' 节') : '全部'}</div><div class=""done-stat-lbl"">已巡检章节</div></div>
        <div class=""done-stat""><div class=""done-stat-val"">${thirdVal}</div><div class=""done-stat-lbl"">${thirdLbl}</div></div>
      </div>
      <div class=""done-courses"">
        <div class=""done-courses-head""><span>已完成科目清单</span><span>${courses.length} / ${courses.length}</span></div>
        ${courseRows}
      </div>
      ${d.completedAt ? `<div class=""done-time"">检查完成时间：${esc(d.completedAt)}</div>` : ''}
      <div class=""done-actions"">
        <button class=""primary"" onclick=""window.__viewTree()"">查看四级课程树</button>
        <button onclick=""window.__rescan()"">重新检查</button>
      </div>
    </div>`;
  }

  const kindLabel = { video:'视频', work:'作业', survey:'问卷', discussion:'讨论', vote:'投票', document:'文档', other:'任务' };

  function esc(s) {
    return String(s || '').replace(/[&<>""]/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','""':'&quot;'}[c]));
  }

  function taskHtml(t, activeId, busy) {
    const cls = t.state === 'done' ? 'done' : (t.kind || 'other');
    const lbl = t.state === 'done' ? '已完成' : (kindLabel[t.kind] || '任务');
    const isAct = t.id === activeId;
    const path = [t.courseName, t.chapterTitle, t.lessonName].filter(Boolean).join(' ▸ ');
    return `<div class=""task-row${isAct ? ' active' : ''}"">
      <span class=""pill ${cls}"">${lbl}</span>
      <div class=""task-info"">
        <div class=""task-name"">${esc(t.name)}</div>
        <div class=""task-meta"">${esc(activeTab === 'tree' ? t.status : (path + ' · ' + t.status))}${t.preview ? ' ｜ ' + esc(t.preview.slice(0, 60)) : ''}</div>
      </div>
      <div class=""line"">
        ${t.state !== 'done' ? `<button ${busy ? 'disabled' : ''} onclick=""window.__act('runOne',${t.id})"">处理</button>` : ''}
        <button onclick=""window.__act('openOne',${t.id})"">打开</button>
      </div>
    </div>`;
  }

  window.__act = (action, id) => send(action, { id });

  function renderBody(d) {
    const box = $('content');
    const tasks = d.tasks || [];
    const pending = tasks.filter(t => t.state !== 'done');
    $('cTree').textContent = (d.courses || []).length;
    $('cTodo').textContent = pending.length;
    $('cVideo').textContent = pending.filter(t => t.kind === 'video').length;
    $('cWork').textContent = pending.filter(t => t.kind === 'work' || t.kind === 'survey').length;
    $('cInteract').textContent = pending.filter(t => t.kind === 'discussion' || t.kind === 'vote').length;

    const allDone = isAllDone(d);
    if (allDone && dismissedSeq !== (d.doneSeq || 0)) {
      box.innerHTML = renderAllDoneView(d);
      return;
    }
    const doneBanner = allDone
      ? `<div class=""done-banner""><span>✓ 全部作业已完成（已检查 ${(d.courses || []).length} 门课程，0 项待办）</span><button onclick=""window.__showDone()"">显示完成界面</button></div>`
      : '';

    if (activeTab === 'tree') {
      if (!d.courses || !d.courses.length) {
        box.innerHTML = `<div class=""empty"">${d.loggedIn ? '点击「开始检查」扫描全部科目的四级目录。' : '请在右侧扫码登录学习通。'}</div>`;
        return;
      }
      let html = doneBanner;
      for (const c of d.courses) {
        const cTasks = tasks.filter(t => t.courseId === c.id);
        const cPending = cTasks.filter(t => t.state !== 'done').length;
        const openAttr = cPending > 0 ? ' open' : '';
        html += `<details class=""course""${openAttr}><summary>
          <span>${String(c.id).padStart(2,'0')}. ${esc(c.name)}</span>
          <span class=""badge ${cPending ? 'todo' : 'ok'}"">${cPending ? (cPending + ' 项待办') : (c.status || '全部完成')}</span>
        </summary><div class=""course-body"">`;
        if (c.note) html += `<div class=""sub"" style=""color:var(--warn);margin-bottom:6px"">${esc(c.note)}</div>`;
        if (c.standaloneWorks && c.standaloneWorks.length) {
          html += `<div class=""chapter-block""><div class=""chapter-title"">📋 科目独立作业 / 任务</div>`;
          for (const w of c.standaloneWorks) html += taskHtml(w, d.activeTaskId, d.busy);
          html += `</div>`;
        }
        if (c.chapters && c.chapters.length) {
          for (const ch of c.chapters) {
            html += `<div class=""chapter-block""><div class=""chapter-title"">📂 ${esc(ch.title)}</div>`;
            for (const ls of (ch.lessons || [])) {
              html += `<div class=""lesson-block""><div class=""lesson-title"">📖 ${esc(ls.name)}${ls.status ? ' · ' + esc(ls.status) : ''}</div>`;
              for (const t of (ls.tasks || [])) html += taskHtml(t, d.activeTaskId, d.busy);
              html += `</div>`;
            }
            html += `</div>`;
          }
        } else if (!c.standaloneWorks || !c.standaloneWorks.length) {
          html += `<div class=""sub"">${c.status === '等待检查' ? '等待扫描…' : '本科目所有章节与任务均已完成。'}</div>`;
        }
        html += `</div></details>`;
      }
      box.innerHTML = html;
      return;
    }

    let list = pending;
    if (activeTab === 'video') list = pending.filter(t => t.kind === 'video');
    else if (activeTab === 'work') list = pending.filter(t => t.kind === 'work' || t.kind === 'survey');
    else if (activeTab === 'interact') list = pending.filter(t => t.kind === 'discussion' || t.kind === 'vote');

    if (!list.length) {
      box.innerHTML = doneBanner + `<div class=""empty"">当前分类没有待办项目。</div>`;
      return;
    }
    box.innerHTML = doneBanner + `<div class=""panel"">` + list.map(t => taskHtml(t, d.activeTaskId, d.busy)).join('') + `</div>`;
  }

  function render(d) {
    state = d;
    $('msg').textContent = d.message || '';
    $('detail').textContent = d.detail || '';
    $('dot').className = 'dot' + (d.busy ? ' busy' : isAllDone(d) ? ' ok' : d.phase === 'error' ? ' err' : d.phase === 'warn' ? ' warn' : '');
    $('prog').max = Math.max(1, d.progressMax || 1);
    $('prog').value = Math.min(d.progressVal || 0, $('prog').max);
    $('btnScan').disabled = !d.loggedIn || d.busy;
    $('btnRun').disabled = !d.loggedIn || d.busy || !(d.tasks || []).some(t => t.state !== 'done');
    $('btnStop').hidden = !d.busy;
    $('bal').textContent = d.balanceText || '';
    if (d.config) {
      $('autoPlay').checked = !!d.config.autoPlay;
      $('autoWork').checked = !!d.config.autoWork;
      $('autoSubmitHomework').checked = d.config.autoSubmitHomework !== false;
      $('autoSubmit').checked = !!d.config.autoSubmit;
      $('autoVote').checked = !!d.config.autoVote;
      $('muted').checked = !!d.config.muted;
      $('rate').value = String(d.config.playbackRate || 0);
      $('rightZoom').value = String(d.config.rightZoom || 0.85);
      $('provider').value = d.config.modelProvider || 'deepseek';
    }
    renderBody(d);
  }

  if (host) {
    host.addEventListener('message', e => {
      if (e.data && e.data.type === 'state') render(e.data);
    });
    send('ready');
  }
})();
</script>
</body>
</html>";
    }
}
