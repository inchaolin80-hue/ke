using System;

namespace Keban
{
    public static class ChaoxingScripts
    {
        // 1. Scan "我学的课"
        public const string ScanCourses = @"(() => {
  'use strict';
  if (!/(^|\.)(chaoxing|xuexitong)\.com$/i.test(location.hostname)) return null;
  if (!/\/visit\/interaction|\/base$|\/mycourse\/(list|index)/i.test(location.pathname)) return null;
  const q = (s, p) => (p || document).querySelector(s);
  const all = (s, p) => Array.from((p || document).querySelectorAll(s) || []);
  const text = s => String(s || '').replace(/\s+/g, ' ').trim();
  const list = q('#courseList') || q('.learnCourse')?.parentElement;
  if (!list || q('#myTeach.current')) return null;
  const links = all('.learnCourse .course-info a[href*=""/visit/stucoursemiddle""],.learnCourse .course-cover a[href*=""/visit/stucoursemiddle""]', list);
  const seen = new Map();
  for (const n of links) {
    try {
      const u = new URL(n.href, location.href);
      const cid = u.searchParams.get('courseid') || u.searchParams.get('courseId') || '';
      const clz = u.searchParams.get('clazzid') || u.searchParams.get('clazzId') || '';
      const k = cid + '/' + clz;
      const card = n.closest('.learnCourse');
      const name = text(card?.querySelector('.course-info .color1')?.innerText) || text(n.title) || text(n.innerText);
      if (/^\d+\/\d+$/.test(k) && name) seen.set(k, { key: k, name: name.slice(0, 120), url: u.href });
    } catch {}
  }
  if (seen.size || /暂无课程|还没有课程/.test(list.innerText || '')) return { ok: true, rows: Array.from(seen.values()) };
  return null;
})()";

        // 2. Click left menu: mode = 'work' (作业 or 任务) | 'chapters' (章节)
        public static string ClickMenu(string mode)
        {
            string m = mode == "work" ? "work" : "chapters";
            return @"((mode) => {
  'use strict';
  if (!/\/mycourse\/stu\/?$/i.test(location.pathname)) return null;
  const all = s => Array.from(document.querySelectorAll(s) || []);
  const shown = n => n && n.getClientRects().length > 0 && getComputedStyle(n).visibility === 'visible';
  const label = n => String(n?.innerText || n?.textContent || '').replace(/\s+/g, ' ').trim();
  const items = all('.stuNavigationList li[id^=nav_], .left_nav li, .nav_list li').filter(shown);
  if (!items.length) return null;
  const targets = mode === 'work' ? ['作业', '任务'] : ['章节'];
  for (const dest of targets) {
    const n = items.find(x => label(x.querySelector('.nav_content') || x) === dest);
    if (n) {
      if (n.classList.contains('curNav') || n.classList.contains('active')) return { ok: true, matched: dest };
      n.click();
      return { ok: true, matched: dest, clicked: true };
    }
  }
  return { ok: false, missing: true };
})('" + m + "')";
        }

        // 3. Scan standalone works (/work/list)
        public const string ScanWorks = @"(() => {
  'use strict';
  if (!/\/work\/list\/?$/i.test(location.pathname)) return null;
  const all = s => Array.from(document.querySelectorAll(s) || []);
  const text = s => String(s || '').replace(/\s+/g, ' ').trim();
  const items = all('li[data],li[onclick^=goTask],.work-list li,.workList li').filter(n => n.querySelector('.status,.work-status'));
  const rows = [];
  for (const n of items) {
    const name = text(n.querySelector('.right-content .overHidden2,.work-title,.title')?.innerText || (n.innerText || '').split('\n')[0]);
    const status = text(n.querySelector('.status,.work-status')?.innerText);
    const detail = text(n.innerText).slice(0, 400);
    const done = /已完成|已提交|已交|待批阅|待批改|已批阅|已批改|已评分|已通过|批阅中|待评阅/.test(status);
    const todo = /未交|未提交|待提交|未完成|待完成|退回|重做|补交|未作答|继续作答|未开始|待作答/.test(status);
    if (done) continue;
    let url = '';
    try {
      const raw = n.getAttribute('data') || n.querySelector('a[href*=""/work/""]')?.href;
      if (raw) url = new URL(raw, location.href).href;
    } catch {}
    const dm = detail.match(/(?:截止(?:时间)?|结束时间|至)\s*[：:]?\s*((?:\d{4}[-/.年])?\d{1,2}[-/.月]\d{1,2}日?(?:\s+\d{1,2}:\d{2})?)/);
    rows.push({ name: name.slice(0, 140), state: todo ? 'work' : 'review', status: status || '待确认', date: dm ? dm[1] : '', url });
  }
  if (rows.length || items.length || /暂无作业|没有作业|没有相关作业|暂无数据/.test(document.body.innerText || '')) {
    return { ok: true, rows };
  }
  return null;
})()";

        // 4. Scan 4-tier chapter tree (/mycourse/studentcourse)
        public const string ScanChaptersTree = @"(() => {
  'use strict';
  if (!/\/mycourse\/studentcourse\/?$/i.test(location.pathname)) return null;
  const all = (s, p) => Array.from((p || document).querySelectorAll(s) || []);
  const text = s => String(s || '').replace(/\s+/g, ' ').trim();
  const items = all('.chapter_item[id^=""cur""],.chapter_item[onclick^=""toOld""]');
  const rows = [];
  for (const n of items) {
    const t = n.querySelector('.catalog_task');
    const name = text(n.querySelector('.catalog_name')?.innerText || n.title) || '小节';
    const countStr = text(t?.querySelector('[class*=""catalog_points_""]')?.innerText);
    const done = !!(t?.querySelector('.icon_yiwanc') || /已完成/.test(text(t?.innerText)) || countStr === '0');
    const key = n.id || '';
    const unit = n.closest('.chapter_unit') || n.closest('.units');
    let chapTitle = '';
    if (unit) {
      const h = unit.querySelector(':scope > .chapter_head, :scope > .catalog_title, :scope > .catalog_name_top, :scope > .unit_title, :scope > h2, :scope > h3, .chapter_head, .catalog_title');
      chapTitle = text(h?.innerText);
    }
    if (!chapTitle) {
      const m = name.match(/^(\d+)\./);
      chapTitle = m ? ('第 ' + m[1] + ' 章') : '课程章节';
    }
    if (done) continue;
    const total = Number(countStr) || 0;
    const locked = !!(n.querySelector('[class*=lock]') || /未开放|已锁定|未解锁|暂不可/.test(text(t?.innerText)));
    let directUrl = '';
    if (t || total > 0) {
      rows.push({
        key,
        name: name.slice(0, 140),
        chapterTitle: chapTitle.slice(0, 100),
        pendingCount: total,
        locked,
        url: directUrl
      });
    }
  }
  if (items.length || /暂无章节|暂无数据/.test(document.body.innerText || '')) {
    return { ok: true, totalSections: items.length, rows };
  }
  return null;
})()";

        // 5. Enter section from chapter list OR switch section from study sidebar
        public static string SwitchSection(string sectionKey)
        {
            return @"((key) => {
  'use strict';
  const all = (s, p) => Array.from((p || document).querySelectorAll(s) || []);
  const shown = n => n && n.getClientRects().length > 0 && getComputedStyle(n).visibility === 'visible';
  const text = n => String(n?.innerText || n?.textContent || '').replace(/\s+/g, ' ').trim();
  if (/\/mycourse\/studentcourse\/?$/i.test(location.pathname)) {
    const n = document.getElementById(key);
    if (n && shown(n)) { n.scrollIntoView({ block: 'center' }); n.click(); return { ok: true, mode: 'entered' }; }
    return null;
  }
  if (!/\/(?:mycourse|mycourse\/mooc2)\/studentstudy\/?$/i.test(location.pathname)) return null;
  const blocked = all('.maskDiv,.vjs-modal-dialog,.ans-timelineobjects,.ans-timelineobjectsbg,.quiz-container,[role=""dialog""],.captcha,[class*=captcha]')
    .some(n => shown(n) && /验证|人脸|验证码|暂停学习|签到/.test(text(n)));
  if (blocked) return { ok: true, mode: 'challenge' };
  const card = document.querySelector('iframe#iframe');
  if (!card) return null;
  try {
    const u = new URL(card.src, location.href);
    const kid = u.searchParams.get('knowledgeid') || u.searchParams.get('knowledgeId') || '';
    if ('cur' + kid === key) return { ok: true, mode: 'here' };
  } catch {}
  const side = document.getElementById(key);
  if (!side) return null;
  const handler = /^getTeacherAjax\s*\(/;
  const link = [side, ...all('.posCatalog_name,[onclick*=""getTeacherAjax""]', side)]
    .find(n => n && handler.test((n.getAttribute('onclick') || '').trim()));
  if (link) { link.scrollIntoView({ block: 'center' }); link.click(); return { ok: true, mode: 'clicked' }; }
  side.click();
  return { ok: true, mode: 'clicked' };
})('" + sectionKey + "')";
        }

        // 6. Inspect cards in current study section tab
        public static string ScanCards(string sectionKey, int tabIndex)
        {
            return @"((key, tab) => {
  'use strict';
  if (!/\/(?:mycourse|mycourse\/mooc2)\/studentstudy\/?$/i.test(location.pathname)) return null;
  const q = (s, p) => (p || document).querySelector(s);
  const all = (s, p) => Array.from((p || document).querySelectorAll(s) || []);
  const text = s => String(s || '').replace(/\s+/g, ' ').trim();
  const card = q('iframe#iframe');
  if (!card) return null;
  const tabs = all('#prev_tab li[cardid]');
  if (tab > 0 && tabs[tab] && !tabs[tab].classList.contains('active')) {
    tabs[tab].click();
    return { ok: true, mode: 'switching-tab', totalTabs: Math.max(1, tabs.length) };
  }
  let doc;
  try { doc = card.contentDocument; } catch { return null; }
  if (!doc || doc.readyState === 'loading') return null;
  try {
    const u = new URL(doc.URL, location.href);
    const kid = u.searchParams.get('knowledgeid') || u.searchParams.get('knowledgeId') || '';
    const num = Number(u.searchParams.get('num') || 0);
    if ('cur' + kid !== key || num !== tab) return null;
  } catch { return null; }
  const attachments = all('.ans-attach-ct', doc);
  const own = (n, s) => all(s, n).filter(e => e.closest('.ans-attach-ct') === n);
  const jobs = attachments.filter(n => own(n, '.ans-job-icon').length);
  if (!jobs.length && doc.readyState !== 'complete') return null;
  const rows = jobs.map((n, index) => {
    const badge = own(n, '.ans-job-icon')[0];
    const hint = text(badge.getAttribute('aria-label') || badge.title || n.querySelector('.task-condition-text')?.innerText);
    const frames = own(n, 'iframe[src]');
    const player = frames.find(f => /\/modules\/video\/index\.html/i.test(f.getAttribute('src') || ''));
    const frame = player || own(n, 'iframe')[0];
    const rawSrc = frame?.getAttribute('src') || '';
    let path = '';
    try { path = new URL(rawSrc, doc.URL).pathname; } catch {}
    let innerTxt = '';
    try { innerTxt = text(frame?.contentDocument?.body?.innerText || '').slice(0, 200); } catch {}
    const meta = text((frame?.getAttribute('data') || '') + ' ' + (frame?.title || '') + ' ' + hint + ' ' + innerTxt);
    const isVideo = !!player && !/音频/.test(hint);
    const isWork = /\/modules\/(?:zt\/)?(?:work|worktype|workaudio)\//i.test(path) || badge.classList.contains('ans-job-work');
    const isSurvey = !isVideo && !isWork && (/questionnaire|survey|wenjuan|问卷/i.test(path + ' ' + meta));
    const isDiscuss = !isVideo && !isWork && !isSurvey && (/\/insertbbs\//i.test(path) || /讨论/.test(hint + ' ' + innerTxt.slice(0, 30)));
    const isVote = !isVideo && !isWork && !isSurvey && !isDiscuss && (/\/(?:insert)?vote/i.test(path) || /投票/.test(hint));
    const isDoc = !isVideo && !isWork && !isSurvey && !isDiscuss && !isVote && /\/(pdf|ppt|doc|document)\//i.test(path);
    const kind = isVideo ? 'video' : isWork ? 'work' : isSurvey ? 'survey' : isDiscuss ? 'discussion' : isVote ? 'vote' : isDoc ? 'document' : 'other';
    const videoBadge = n.matches('.videoContainer') && badge.matches('.ans-job-video.ans-job-icon-clear');
    const marked = n.classList.contains('ans-job-finished') || badge.classList.contains('ans-job-finished');
    const done = marked || (!videoBadge && /已完成|已通过/.test(hint) && !/未完成/.test(hint));
    const labelMap = { video: '视频', work: '章节作业', survey: '问卷', discussion: '课堂讨论', vote: '投票', document: '文档阅读', other: '其他任务' };
    const statusMap = { video: '未看完', work: '章节作业待完成', survey: '问卷待填写', discussion: '讨论待回复', vote: '投票待选择', document: '文档待阅读', other: '待核对' };
    const vkey = player ? (player.getAttribute('jobid') || player.getAttribute('objectid') || '') : '';
    return {
      index,
      tab,
      slot: attachments.indexOf(n) + 1,
      kind,
      videoKey: vkey,
      state: done ? 'done' : isVideo ? 'video' : (isWork || isSurvey) ? 'work' : 'review',
      status: done ? '已完成' : statusMap[kind],
      name: text(frame?.title) || (labelMap[kind] + ' ' + (index + 1))
    };
  });
  return { ok: true, totalTabs: Math.max(1, tabs.length), rows };
})('" + sectionKey + "', " + tabIndex + ")";
        }

        // 7. Video playback control (play/watch/mute/rate)
        public static string ControlVideo(string sectionKey, int tabIndex, int slot, bool start, bool muted, double rate)
        {
            return @"((key, tab, slot, start, muted, rate) => {
  'use strict';
  const q = (s, p) => (p || document).querySelector(s);
  const all = (s, p) => Array.from((p || document).querySelectorAll(s) || []);
  const shown = n => n && n.getClientRects().length > 0 && getComputedStyle(n).visibility === 'visible';
  const text = n => String(n?.innerText || n?.textContent || '').replace(/\s+/g, ' ').trim();
  const blocked = d => all('.maskDiv,.vjs-modal-dialog,.ans-timelineobjects,.ans-timelineobjectsbg,.quiz-container,[role=""dialog""],.captcha,[class*=captcha]', d)
    .some(n => shown(n) && /验证|人脸|验证码|单选|多选|判断题|签到|提交答案/.test(text(n)));
  const card = q('iframe#iframe');
  if (!card || !card.contentDocument) return null;
  const doc = card.contentDocument;
  const block = all('.ans-attach-ct', doc)[slot - 1];
  if (!block) return null;
  const badge = q('.ans-job-icon', block);
  const done = block.classList.contains('ans-job-finished') || !!badge?.classList.contains('ans-job-finished');
  const pf = all('iframe[src]', block).find(f => /\/modules\/video\/index\.html/i.test(f.getAttribute('src') || ''));
  const child = pf?.contentDocument;
  const v = q('video', child);
  if (!v) return { ok: true, mode: 'waiting', done };
  v.muted = !!muted;
  if (blocked(document) || blocked(doc) || blocked(child)) {
    if (!v.paused) v.pause();
    return { ok: true, mode: 'challenge', done };
  }
  if (done) return { ok: true, mode: 'confirmed', done: true, position: Math.floor(v.currentTime || 0), duration: Math.ceil(v.duration || 0) };
  if (start && v.paused && !v.ended) {
    block.scrollIntoView({ block: 'center' });
    const playBtn = q('.vjs-big-play-button', child);
    if (playBtn && shown(playBtn)) playBtn.click();
    else v.play().catch(() => {});
  }
  try {
    const rateItems = all('.vjs-playback-rate .vjs-menu-item', child);
    const avail = rateItems.map(el => parseFloat(text(el))).filter(x => x > 0 && x <= 4);
    const want = rate > 0 ? rate : (avail.length ? Math.max(...avail) : 0);
    if (want > 0 && Math.abs(v.playbackRate - want) > 0.05) {
      const btn = rateItems.find(el => Math.abs(parseFloat(text(el)) - want) < 0.05);
      if (btn) btn.click();
      else v.playbackRate = want;
    }
  } catch {}
  return {
    ok: true,
    mode: v.error ? 'error' : v.ended ? 'ended' : v.paused ? 'paused' : 'playing',
    done,
    position: Math.floor(v.currentTime || 0),
    duration: Number.isFinite(v.duration) ? Math.ceil(v.duration) : 0,
    actualRate: v.playbackRate || 1
  };
})('" + sectionKey + "', " + tabIndex + ", " + slot + ", " + (start ? "true" : "false") + ", " + (muted ? "true" : "false") + ", " + rate.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")";
        }

        // 8. Click card preview inside embedded task iframes ONLY (never click outer studentstudy shell tabs!)
        public static string ClickCardEntry(string targetKind)
        {
            string safeKind = (targetKind ?? "").Replace("'", "");
            return @"((kind) => {
  'use strict';
  const p = location.pathname || '';
  if (/\/studentstudy\/?$|\/studentcourse\/?$|\/mooc2-ans\/mycourse\//i.test(p)) return null;
  if (/\/(login|passport|exam|video|pdf|ppt|audio)\b/i.test(p)) return null;
  if (kind === 'discussion' && !/insertbbs|bbs|discuss|topic|groupweb|mobilelearn/i.test(location.href)) return null;
  if ((kind === 'survey' || kind === 'vote') && /insertbbs|\/work\//i.test(location.href)) return null;

  const all = s => Array.from(document.querySelectorAll(s) || []);
  const shown = n => n && n.getClientRects().length > 0 && getComputedStyle(n).visibility === 'visible' && getComputedStyle(n).display !== 'none';
  const text = n => String(n?.innerText || n?.textContent || '').replace(/\s+/g, ' ').trim();
  if (all('textarea, [contenteditable=""true""], iframe.edui-editor-iframe, input[type=radio], input[type=checkbox]').some(shown)) {
    return { ok: true, mode: 'ready-here', url: location.href };
  }
  const selectors = '.topic-item, .discussion-item, .bbsDetail, .bbs_detail, .bbsCon, .topicList li, .topic-list li, [data-topicid], .vote-card, .questionnaire-card, .survey-card, .ans-job-cont, .card, .item, [onclick], a[href], button, div';
  const nodes = all(selectors).filter(n => shown(n) && !n.closest('.disabled,[disabled]'));
  const good = nodes.filter(n => {
    const t = text(n);
    const oc = n.getAttribute('onclick') || '';
    const href = n.getAttribute('href') || '';
    if (!t || t.length > 600) return false;
    if (/^(?:已完成|已参与|已回复|已提交|已结束|返回)$/.test(t)) return false;
    return /讨论|问卷|投票|手动结束|调研|去参与|进入|填写|作答|自画像|分享|互动/.test(t) || /topic|bbs|discuss|questionnaire|survey|vote|active|open|detail|toDetail/i.test(oc + ' ' + href);
  });
  const filtered = good.filter(n => n.tagName !== 'BODY' && !good.some(m => m !== n && n.contains(m) && text(m).length > 3));
  const pending = filtered.filter(n => !/已完成|已参与|已回复|已提交/.test(text(n)));
  const target = pending[0] || filtered[0];
  if (!target) return null;
  const href = target.getAttribute('href') || target.closest('a[href]')?.getAttribute('href') || '';
  if (href && /^https?:/i.test(href)) {
    return { ok: true, mode: 'url', url: href, label: text(target).slice(0, 120) };
  }
  target.scrollIntoView({ block: 'center' });
  target.click();
  // Some Chaoxing vote/survey cards attach jQuery click listeners on a parent card wrapper
  const cardWrap = target.closest('[onclick], .card, .item, .vote-card, .survey-card, .questionnaire-card, .ans-job-cont, div');
  if (cardWrap && cardWrap !== target) {
    try { cardWrap.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true })); } catch {}
  }
  return { ok: true, mode: 'clicked', label: text(target).slice(0, 120), frameUrl: location.href };
})('" + safeKind + "')";
        }

        // 8b. Open a discussion topic inside the study page right sidebar (讨论 tab -> 查看更多评论 / topic item)
        public const string OpenSidebarDiscussion = @"(() => {
  'use strict';
  const all = (s, p) => Array.from((p || document).querySelectorAll(s) || []);
  const shown = n => n && n.getClientRects().length > 0 && getComputedStyle(n).visibility === 'visible' && getComputedStyle(n).display !== 'none';
  const text = n => String(n?.innerText || n?.textContent || '').replace(/\s+/g, ' ').trim();
  const moreBtns = all('a, button, span, div, p').filter(n => shown(n) && /^查看更多评论$|^去回复$|^参与讨论$|^回复$/.test(text(n)));
  if (moreBtns.length) {
    moreBtns[0].scrollIntoView({ block: 'center' });
    moreBtns[0].click();
    return { ok: true, mode: 'clicked-more', label: text(moreBtns[0]) };
  }
  const tab = all('li, a, span, div').find(n => shown(n) && /^讨论(?:\(\d+\))?$/.test(text(n)));
  if (tab && !tab.classList.contains('active') && !tab.classList.contains('cur')) {
    tab.click();
    return { ok: true, mode: 'clicked-tab', label: text(tab) };
  }
  const topic = all('.topic-title, .topicTitle, .discuss_title, .bbs_title, .topic-item, .topicList li').find(n => shown(n) && text(n).length >= 2);
  if (topic) {
    topic.scrollIntoView({ block: 'center' });
    topic.click();
    return { ok: true, mode: 'clicked-topic', label: text(topic).slice(0, 80) };
  }
  return null;
})()";

        // 9. Universal Discussion Reader & Filler (runs in ANY frame/page, including groupweb.chaoxing.com!)
        public static string DiscussionAction(string op, string replyText)
        {
            string escaped = (replyText ?? "").Replace("\\", "\\\\").Replace("'", "\\'").Replace("\r", "").Replace("\n", "\\n");
            return @"((op, replyText) => {
  'use strict';
  const all = s => Array.from(document.querySelectorAll(s) || []);
  const shown = n => n && n.getClientRects().length > 0 && getComputedStyle(n).visibility === 'visible' && getComputedStyle(n).display !== 'none';
  const text = n => String(n?.innerText || n?.textContent || '').replace(/\s+/g, ' ').trim();
  if (/\/(login|passport|exam)\b/i.test(location.pathname)) return null;
  // Find reply editor (exclude search boxes and AI assistant inputs!)
  const rawFields = all('textarea, [contenteditable=""true""], [contenteditable=""""], iframe.edui-editor-iframe, iframe[id^=""ueditor_""], .edui-editor-iframeholder iframe')
    .filter(n => {
      if (!shown(n) || n.closest('.search,.searchBox,.edui-toolbar,.toolbar,[class*=ai-],[class*=assistant],[class*=robot]')) return false;
      const ph = (n.getAttribute('placeholder') || '') + ' ' + (n.getAttribute('aria-label') || '');
      if (/搜索|提问|AI助教|问我/.test(ph)) return false;
      return true;
    });
  const fields = rawFields.map(n => {
    if (n.tagName === 'IFRAME') { try { return n.contentDocument?.body || null; } catch { return null; } }
    return n;
  }).filter(n => n && (n.matches('textarea') || n.isContentEditable));
  if (!fields.length) return null;
  // Make sure this is a discussion page, not a multi-question survey/work
  if (all('input[type=radio],input[type=checkbox]').filter(shown).length >= 2) return null;

  const btns = all('button, a, [role=button], input[type=submit], input[type=button], .btn, .submitBtn, .bluebtn, .replyBtn, .addReply')
    .filter(b => shown(b) && /^(?:发表|发表回复|发布|发布回复|回复|发送|提交|发表讨论|提交讨论|提交回复|参与讨论|发表评论|确定)$/.test(text(b).replace(/\s/g, '')));

  if (op === 'read') {
    const already = all('.myReply,.my-reply,.my-comment').some(shown);
    const titleEl = all('.topic-title,.topicTitle,.bbs-title,.discuss-title,.title,h1,h2,h3').find(shown);
    const bodyEl = all('.topic-content,.topicContent,.bbs-content,.discuss-content,.topic-body,.content,.desc,.main-content,p').find(n => shown(n) && text(n).length >= 6 && !n.closest('.comment-list,.reply-list,.replyList'));
    const title = text(titleEl || document.title).slice(0, 200);
    const body = text(bodyEl || document.body).slice(0, 1200);
    return { ok: true, already, title, body, hasButton: btns.length > 0, url: location.href };
  }
  const f = fields[0];
  if (op === 'fill') {
    if (f.matches('textarea')) {
      Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype, 'value').set.call(f, replyText);
    } else {
      const ed = Object.values(window.UE?.instants || {}).find(e => e?.body === f);
      if (ed && typeof ed.setContent === 'function') { ed.setContent('<p>' + replyText + '</p>'); ed.sync?.(); }
      else { f.textContent = replyText; }
    }
    f.dispatchEvent(new Event('input', { bubbles: true }));
    f.dispatchEvent(new Event('change', { bubbles: true }));
    return { ok: true, filled: true };
  }
  if (op === 'submit') {
    if (!btns.length) return { ok: false, reason: '未找到发表按钮' };
    btns[0].click();
    return { ok: true, submitted: true };
  }
  return null;
})('" + op + "', '" + escaped + "')";
        }

        // 10. Universal Questionnaire / Survey / Vote / Homework Reader & Filler (runs in ANY frame/page!)
        public static string UniversalFormAction(string op, string qId, string answersJson)
        {
            string safeId = (qId ?? "").Replace("\\", "\\\\").Replace("'", "\\'");
            string safeAns = string.IsNullOrEmpty(answersJson) ? "[]" : answersJson;
            return @"((op, targetId, answers) => {
  'use strict';
  const all = (s, p) => Array.from((p || document).querySelectorAll(s) || []);
  const shown = n => n && n.getClientRects().length > 0 && getComputedStyle(n).visibility === 'visible' && getComputedStyle(n).display !== 'none';
  const text = n => String(n?.innerText || n?.textContent || '').replace(/[\u200b\ufeff]/g, '').replace(/\s+/g, ' ').trim();
  if (/\/(login|passport|exam)\b/i.test(location.pathname)) return null;
  // NEVER treat the outer Chaoxing study shell or chapter list as a survey/homework form!
  if (/\/studentstudy\/?$|\/studentcourse\/?$|\/mooc2-ans\/mycourse\//i.test(location.pathname)) return null;
  if (all('.geetest_panel,.captcha-container,.verify-code,.faceVerify').some(shown)) return { ok: true, state: 'challenge' };

  const title = text(all('.ceyan_name h3,.mark_title,.workTitle,.survey-title,.top_title,.header h1,h1,h2').find(shown)) || text(document.title);
  const isSurvey = /questionnaire|survey|wenjuan|vote/i.test(location.pathname) || /问卷|投票|调研|调查/.test(title + ' ' + text(document.body).slice(0, 120));
  const doneBanner = all('.status,.work-status,.testTit_status,.success,.submit-success,.tip').filter(shown).map(text)
    .some(s => /^(?:已提交|已完成|已提交问卷|感谢参与|已投票|投票成功|提交成功|已结束)[!！。]?$/.test(s));
  if (doneBanner && op === 'read') return { ok: true, state: 'done', title };

  const optSel = 'input[type=radio],input[type=checkbox],[role=radio],[role=checkbox],.answerBg,.choice-item,.option-item,.option_item,.opt_item,.selectItem,.answer_item,.question_option,.voteOption,.vote-option,.voteItem,.el-radio,.el-checkbox,.ant-radio-wrapper,.ant-checkbox-wrapper';
  const inpSel = 'textarea,input[type=text],input:not([type]),[contenteditable=""true""],iframe.edui-editor-iframe,.edui-editor-iframeholder iframe';

  const rowSel = '.questionLi,[id^=""question""],[data-question-id],.question-item,.TiMu,.mark_item,.que_item,.topic_item,.topicItem,.survey-item,.question_item,.ques_item,.problem_item,.subject_item,.questionnaire-item';
  let rows = all(rowSel).filter(el => shown(el) && el.id !== 'fanyaMarking' && !el.closest('#topicNumberScroll,[id^=""answerSheet""],nav'));
  rows = rows.filter(el => !rows.some(other => other !== el && el.contains(other)));
  if (!rows.length) {
    // Fallback for Chaoxing 问卷 / 投票 pages where each question is a div/li with numbered header + options/inputs
    const blocks = all('div,section,li,article').filter(el => {
      if (!shown(el)) return false;
      const t = text(el);
      if (!/^(?:第\s*)?\d{1,3}\s*(?:[.．、\s]|必答|选答|\[|【)/.test(t) || t.length > 3000) return false;
      const hasInput = !!el.querySelector(optSel + ',' + inpSel);
      const hasAlphaOpt = all('li,div,label,p', el).some(c => shown(c) && /^[A-H]\s*[.．、]/.test(text(c)));
      return hasInput || hasAlphaOpt;
    });
    rows = blocks.filter(el => !blocks.some(c => c !== el && el.contains(c)));
  }
  if (!rows.length && isSurvey && all(optSel).some(shown)) {
    // Single-question vote page
    rows = [document.body];
  }
  if (!rows.length) return null;

  function parseRow(row, idx) {
    const id = row.id || row.dataset?.questionId || ('q-' + idx);
    let opts = all(optSel, row).filter(n => shown(n) && !n.closest('.toolbar,.edui-toolbar'));
    opts = opts.filter(n => !opts.some(o => o !== n && o.contains(n)));
    if (!opts.length) {
      // Custom Vue/div radio items like 'A.<3h', 'B.3-6h' without native <input>
      const customOpts = all('li,div,label,p', row).filter(n => shown(n) && /^[A-H]\s*[.．、]\s*\S/.test(text(n)) && text(n).length < 180);
      opts = customOpts.filter(n => !customOpts.some(o => o !== n && n.contains(o)));
    }
    const options = opts.map((el, i) => {
      const inp = el.matches('input') ? el : el.querySelector('input[type=radio],input[type=checkbox]');
      const lbl = el.matches('input') ? (el.labels?.[0] || el.closest('label,li,div')) : el;
      const raw = text(lbl);
      const pm = raw.match(/^([A-Z])(?:\s*[.．、:：)）]\s*|\s+)/i);
      const key = (pm ? pm[1] : String.fromCharCode(65 + i)).toUpperCase();
      const body = pm ? raw.slice(pm[0].length).trim() : raw;
      const type = inp?.type || el.getAttribute('role') || '';
      const checked = !!(inp?.checked || el.getAttribute('aria-checked') === 'true' || el.matches('.active,.selected,.checked,.is-checked,.check_answer'));
      return { el, key, text: body || key, type, checked };
    });
    const rawInputs = opts.length ? [] : all(inpSel, row).filter(n => {
      if (!shown(n) || n.closest('.toolbar,.edui-toolbar,.search,.searchBox,[class*=ai-],[class*=assistant]')) return false;
      const ph = (n.getAttribute('placeholder') || '') + ' ' + (n.getAttribute('aria-label') || '');
      if (/搜索|提问|AI助教/.test(ph)) return false;
      return true;
    });
    const editors = rawInputs.map(n => {
      if (n.tagName === 'IFRAME') { try { return n.contentDocument?.body || null; } catch { return null; } }
      return n;
    }).filter(Boolean);

    const head = all('.mark_name,.question-title,.questionTitle,.stem,.Zy_TItle,.vote-title,.title,h2,h3,h4,p', row)
      .find(n => shown(n) && !opts.some(o => o.contains(n)) && text(n).length >= 2);
    let qText = text(head) || text(row).slice(0, 300);
    qText = qText.replace(/^\s*(?:第\s*)?\d{1,3}\s*(?:[.．、\s])?\s*/, '').replace(/^(?:必答|选答)\s*/, '');
    let kind = 'text';
    if (options.length >= 2) {
      kind = /多选|不定项/.test(qText) || options.some(o => o.type === 'checkbox') ? 'multi'
        : /判断/.test(qText) ? 'judge' : 'single';
    } else if (editors.length > 1 || (editors[0] && editors[0].matches('input'))) {
      kind = 'blank';
    }
    const filled = options.some(o => o.checked) || editors.some(e => text(e.matches('input,textarea') ? { innerText: e.value } : e).length > 0);
    return { id, number: idx + 1, kind, question: qText.slice(0, 1200), options, editors, filled };
  }

  const parsed = rows.map(parseRow);
  if (op === 'read') {
    return {
      ok: true,
      state: 'ready',
      title,
      isSurvey,
      url: location.href,
      items: parsed.map(p => ({
        id: p.id,
        number: p.number,
        kind: p.kind,
        question: p.question,
        fields: p.editors.length,
        filled: p.filled,
        subjective: isSurvey,
        options: p.options.map(o => ({ key: o.key, text: o.text }))
      }))
    };
  }
  if (op === 'fill') {
    const p = parsed.find(x => x.id === targetId);
    if (!p) return { ok: false, reason: '未找到题目' };
    if (p.options.length) {
      for (const ans of answers) {
        const opt = p.options.find(o => o.key === ans.toUpperCase());
        if (opt && !opt.checked) {
          opt.el.scrollIntoView({ block: 'center' });
          opt.el.click();
        }
      }
      return { ok: true, filled: true };
    }
    for (let i = 0; i < p.editors.length && i < answers.length; i++) {
      const ed = p.editors[i];
      ed.scrollIntoView({ block: 'center' });
      if (ed.matches('textarea')) {
        Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype, 'value').set.call(ed, answers[i]);
      } else if (ed.matches('input')) {
        Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(ed, answers[i]);
      } else {
        const ue = Object.values(window.UE?.instants || {}).find(u => u?.body === ed);
        if (ue && typeof ue.setContent === 'function') { ue.setContent('<p>' + answers[i] + '</p>'); ue.sync?.(); }
        else { ed.textContent = answers[i]; }
      }
      ed.dispatchEvent(new Event('input', { bubbles: true }));
      ed.dispatchEvent(new Event('change', { bubbles: true }));
    }
    return { ok: true, filled: true };
  }
  if (op === 'submit') {
    const btns = all('button, a, [role=button], input[type=submit], input[type=button], .submitBtn, .submit-btn, .completeBtn, .bluebtn, .btnBlue, .el-button--primary, .ant-btn-primary')
      .filter(b => shown(b) && /^(?:提交|提交作业|交作业|交卷|提交问卷|提交投票|投票|确认提交|保存并提交|完成)$/.test(text(b).replace(/\s/g, '')));
    if (!btns.length) return { ok: false, reason: '未找到提交按钮' };
    btns[0].scrollIntoView({ block: 'center' });
    btns[0].click();
    return { ok: true, submitted: true };
  }
  if (op === 'confirm') {
    const dlg = all('[aria-modal=true],.layui-layer-dialog,dialog[open],[role=dialog],.popDiv,.pop_box,.el-message-box,.ant-modal').find(shown);
    if (!dlg) return { ok: true, confirmed: false };
    const okBtn = all('button,a,[role=button],.btn,.layui-layer-btn0,.el-button--primary', dlg)
      .find(b => shown(b) && /^(?:确定|确认|提交|确认提交)$/.test(text(b).replace(/\s/g, '')));
    if (okBtn) { okBtn.click(); return { ok: true, confirmed: true }; }
    return { ok: true, confirmed: false };
  }
  return null;
})('" + op + "', '" + safeId + "', " + safeAns + ")";
        }
    }
}
