using System.Collections.ObjectModel;
using System.Text;
using SecsLogAnalyzer.Core;

namespace SecsLogAnalyzer;

/// <summary>把解析结果渲染成可筛选的 HTML 报告。</summary>
public static class HtmlReport
{
    private const string Template = """
<!DOCTYPE html>
<html lang="zh-CN">
<head>
<meta charset="utf-8">
<title>SECS 日志分析报告 - {{log_name}}</title>
<style>
  * { box-sizing: border-box; }
  body { font-family: -apple-system, "Segoe UI", "Microsoft YaHei", sans-serif;
         margin: 0; background: #f5f6fa; color: #222; font-size: 13px; }
  header { background: #1f2d3d; color: #fff; padding: 12px 20px;
           display: flex; flex-wrap: wrap; gap: 16px; align-items: center; }
  header h1 { margin: 0; font-size: 18px; font-weight: 500; }
  header .stat { background: rgba(255,255,255,0.1); padding: 4px 10px;
                 border-radius: 4px; font-size: 12px; }
  nav { background: #fff; border-bottom: 1px solid #e0e3eb; padding: 0 20px;
        display: flex; gap: 4px; }
  nav button { border: none; background: transparent; padding: 12px 18px;
               cursor: pointer; border-bottom: 2px solid transparent;
               font-size: 14px; color: #555; }
  nav button.active { color: #1f6feb; border-bottom-color: #1f6feb; }
  main { padding: 16px 20px; }
  .tab { display: none; }
  .tab.active { display: block; }
  .toolbar { display: flex; flex-wrap: wrap; gap: 8px; margin-bottom: 12px;
             align-items: center; }
  .toolbar input, .toolbar select { padding: 6px 10px; border: 1px solid #d0d3eb;
                                     border-radius: 4px; font-size: 13px; }
  table { width: 100%; border-collapse: collapse; background: #fff;
          border-radius: 6px; overflow: hidden; box-shadow: 0 1px 3px rgba(0,0,0,0.05); }
  thead th { background: #f0f2f8; text-align: left; padding: 10px;
             border-bottom: 1px solid #e0e3eb; cursor: pointer;
             user-select: none; white-space: nowrap; }
  thead th:hover { background: #e8ebf3; }
  tbody td { padding: 8px 10px; border-bottom: 1px solid #f0f2f8;
             vertical-align: top; }
  tbody tr:hover { background: #fafbff; }
  .badge { display: inline-block; padding: 2px 8px; border-radius: 10px;
           font-size: 11px; font-weight: 600; }
  .badge.OK { background: #d4f4dd; color: #1a7f37; }
  .badge.RC { background: #ddf4ff; color: #0969da; }
  .badge.NO_reply { background: #fff3c2; color: #9a6700; }
  .badge.no-events { background: #ffe1d4; color: #bc4c00; font-weight: 600; }
  tr.row-no-events { background: #fff8f3; }
  tr.row-no-events:hover { background: #fff1e6; }
  .badge TRANSFER { background: #ddf4ff; color: #0969da; }
  .badge CANCEL { background: #ffe1d4; color: #bc4c00; }
  .badge.cmd { background: #e4e8f5; color: #444; }
  .mono { font-family: Consolas, "Courier New", monospace; font-size: 12px; }
  .cmd-id { color: #0969da; }
  .carrier { font-weight: 600; color: #1a7f37; }
  .path { font-size: 11px; color: #666; }
  .events-list { margin: 0; padding-left: 16px; font-size: 11px; color: #555; }
  .events-list li { margin: 2px 0; }
  .modal-bg { position: fixed; inset: 0; background: rgba(0,0,0,0.5);
              display: none; padding: 30px; z-index: 100; }
  .modal-bg.show { display: block; }
  .modal { background: #fff; max-width: 900px; margin: 0 auto;
           border-radius: 8px; padding: 16px 20px; max-height: 80vh;
           overflow: auto; }
  .modal pre { background: #1f2d3d; color: #d4d4d4; padding: 12px;
               border-radius: 4px; overflow: auto; font-size: 12px; }
  .modal-close { float: right; cursor: pointer; font-size: 18px;
                 color: #999; }
  .hint { color: #888; font-size: 12px; }
  .toolbar label { display: inline-flex; align-items: center; gap: 4px;
                    cursor: pointer; user-select: none; }
</style>
</head>
<body>
<header>
  <h1>SECS 日志分析报告</h1>
  <span class="stat">文件: {{log_name}}</span>
  <span class="stat">消息总数: {{total}}</span>
  <span class="stat">命令: {{cmd_count}}</span>
  <span class="stat">事件: {{evt_count}}</span>
  <span class="stat">告警: {{alm_count}}</span>
  <span class="stat">非 OK 命令: {{fail_count}}</span>
  <span class="stat">无关联事件: {{no_evt_count}}</span>
</header>
<nav>
  <button class="active" data-tab="cmds">命令 ({{cmd_count}})</button>
  <button data-tab="evts">事件 ({{evt_count}})</button>
  <button data-tab="alms">告警 ({{alm_count}})</button>
  <button data-tab="raw">统计 / 原始</button>
</nav>
<main>
  <div id="cmds" class="tab active">
    <div class="toolbar">
      <input id="cmd-filter" type="text" placeholder="过滤: 命令ID / 载具ID / 源 / 目的" style="width:280px">
      <select id="cmd-type-filter">
        <option value="">所有命令类型</option>
        {{cmd_type_options}}
      </select>
      <select id="cmd-status-filter">
        <option value="">所有状态</option>
        <option value="OK">成功 (OK / RC=00)</option>
        <option value="NO_reply">无应答</option>
        {{cmd_status_options}}
      </select>
      <label><input type="checkbox" id="cmd-only-no-events"> 仅显示无关联事件 ({{no_evt_count}})</label>
      <span class="hint">点击表头排序，点击行查看原始报文</span>
    </div>
    <table id="cmd-table">
      <thead>
        <tr>
          <th data-sort="time">时间</th>
          <th data-sort="type">类型</th>
          <th data-sort="cmd_id">命令ID</th>
          <th>载具</th>
          <th>路径 (源 → 目的)</th>
          <th>优先级</th>
          <th data-sort="status">结果</th>
          <th>应答时间</th>
          <th>关联事件</th>
          <th>SysID</th>
        </tr>
      </thead>
      <tbody>{{cmd_rows}}</tbody>
    </table>
  </div>

  <div id="evts" class="tab">
    <div class="toolbar">
      <input id="evt-filter" type="text" placeholder="过滤: CEID / 变量内容" style="width:320px">
      <span class="hint">点击行查看原始报文</span>
    </div>
    <table id="evt-table">
      <thead>
        <tr><th>时间</th><th>CEID</th><th>含义</th><th>RPTID</th><th>变量</th><th>SysID</th></tr>
      </thead>
      <tbody>{{evt_rows}}</tbody>
    </table>
  </div>

  <div id="alms" class="tab">
    <div class="toolbar">
      <input id="alm-filter" type="text" placeholder="过滤: ALID / 告警文本" style="width:320px">
    </div>
    <table id="alm-table">
      <thead>
        <tr><th>时间</th><th>ALCD</th><th>ALID</th><th>告警文本</th><th>SysID</th></tr>
      </thead>
      <tbody>{{alm_rows}}</tbody>
    </table>
  </div>

  <div id="raw" class="tab">
    <h3>消息类型分布</h3>
    <table>
      <thead><tr><th>消息类型</th><th>方向</th><th>数量</th></tr></thead>
      <tbody>{{type_rows}}</tbody>
    </table>
    <h3 style="margin-top:24px">命令类型分布</h3>
    <table>
      <thead><tr><th>命令类型</th><th>数量</th><th>OK</th><th>非OK (RC≠0)</th><th>无应答</th></tr></thead>
      <tbody>{{cmd_type_rows}}</tbody>
    </table>
  </div>
</main>

<div class="modal-bg" id="modal">
  <div class="modal">
    <span class="modal-close" onclick="closeModal()">&times;</span>
    <h3 id="modal-title"></h3>
    <pre id="modal-body"></pre>
  </div>
</div>

<script>
  // 标签切换
  document.querySelectorAll('nav button').forEach(btn => {
    btn.addEventListener('click', () => {
      document.querySelectorAll('nav button').forEach(b => b.classList.remove('active'));
      document.querySelectorAll('.tab').forEach(t => t.classList.remove('active'));
      btn.classList.add('active');
      document.getElementById(btn.dataset.tab).classList.add('active');
    });
  });

  // 行点击 -> 弹窗显示原始报文
  document.querySelectorAll('tr[data-raw]').forEach(tr => {
    tr.addEventListener('click', () => {
      const m = document.getElementById('modal');
      document.getElementById('modal-title').textContent = tr.dataset.title || '';
      document.getElementById('modal-body').textContent = tr.dataset.raw || '';
      m.classList.add('show');
    });
  });
  function closeModal() { document.getElementById('modal').classList.remove('show'); }
  document.getElementById('modal').addEventListener('click', e => {
    if (e.target.id === 'modal') closeModal();
  });

  // 过滤
  function applyCmdFilter() {
    const q = document.getElementById('cmd-filter').value.toLowerCase();
    const t = document.getElementById('cmd-type-filter').value;
    const s = document.getElementById('cmd-status-filter').value;
    const onlyNoEvt = document.getElementById('cmd-only-no-events').checked;
    document.querySelectorAll('#cmd-table tbody tr').forEach(tr => {
      const text = tr.textContent.toLowerCase();
      const tt = tr.dataset.type || '';
      const st = tr.dataset.status || '';
      const noEvt = tr.dataset.noEvents === '1';
      const ok = (!q || text.includes(q)) && (!t || tt === t)
                 && (!s || st === s) && (!onlyNoEvt || noEvt);
      tr.style.display = ok ? '' : 'none';
    });
  }
  document.getElementById('cmd-filter').addEventListener('input', applyCmdFilter);
  document.getElementById('cmd-type-filter').addEventListener('change', applyCmdFilter);
  document.getElementById('cmd-status-filter').addEventListener('change', applyCmdFilter);
  document.getElementById('cmd-only-no-events').addEventListener('change', applyCmdFilter);

  function applyFilter(inputId, tableId) {
    const q = document.getElementById(inputId).value.toLowerCase();
    document.querySelectorAll('#' + tableId + ' tbody tr').forEach(tr => {
      tr.style.display = (!q || tr.textContent.toLowerCase().includes(q)) ? '' : 'none';
    });
  }
  document.getElementById('evt-filter').addEventListener('input', () => applyFilter('evt-filter', 'evt-table'));
  document.getElementById('alm-filter').addEventListener('input', () => applyFilter('alm-filter', 'alm-table'));

  // 简单排序
  document.querySelectorAll('th[data-sort]').forEach(th => {
    th.addEventListener('click', () => {
      const table = th.closest('table');
      const tbody = table.querySelector('tbody');
      const idx = [...th.parentNode.children].indexOf(th);
      const rows = [...tbody.querySelectorAll('tr')];
      rows.sort((a, b) => {
        const av = a.children[idx].textContent.trim();
        const bv = b.children[idx].textContent.trim();
        return av.localeCompare(bv, undefined, {numeric: true});
      });
      rows.forEach(r => tbody.appendChild(r));
    });
  });
</script>
</body>
</html>
""";

    public static void Render(
        string logPath,
        ReadOnlyCollection<Message> messages,
        ReadOnlyCollection<Command> commands,
        ReadOnlyCollection<EventRecord> events,
        ReadOnlyCollection<AlarmRecord> alarms,
        string outPath)
    {
        // 消息类型分布
        var typeCounter = messages
            .GroupBy(m => (m.Sf, m.Direction))
            .Select(g => (Sf: g.Key.Sf, Dir: g.Key.Direction, N: g.Count()))
            .OrderByDescending(x => x.N)
            .ToList();

        var typeRows = new StringBuilder();
        foreach (var (sf, dir, n) in typeCounter)
            typeRows.Append($"<tr><td class=\"mono\">{Esc(sf)}</td><td>{Esc(dir)}</td><td>{n}</td></tr>\n");

        // 命令类型统计
        var typeStats = new Dictionary<string, (int Total, int Ok, int Rc, int NoReply)>();
        foreach (var c in commands)
        {
            if (!typeStats.ContainsKey(c.Type))
                typeStats[c.Type] = (0, 0, 0, 0);
            var s = typeStats[c.Type];
            s.Total++;
            if (c.Status == "OK") s.Ok++;
            else if (c.Status == "NO_reply") s.NoReply++;
            else s.Rc++;
            typeStats[c.Type] = s;
        }
        var orderedStats = typeStats.OrderByDescending(x => x.Value.Total).ToList();

        var cmdTypeRows = new StringBuilder();
        foreach (var (t, s) in orderedStats)
            cmdTypeRows.Append(
                $"<tr><td><span class=\"badge cmd\">{Esc(t)}</span></td>" +
                $"<td>{s.Total}</td><td>{s.Ok}</td>" +
                $"<td>{s.Rc}</td><td>{s.NoReply}</td></tr>\n");

        var cmdTypeOptions = new StringBuilder();
        foreach (var (t, s) in orderedStats)
            cmdTypeOptions.Append($"<option value=\"{Esc(t)}\">{Esc(t)} ({s.Total})</option>\n");

        // 动态 RC 值过滤选项
        var rcCounter = commands
            .Where(c => c.Status != "OK" && c.Status != "NO_reply")
            .GroupBy(c => c.Status)
            .Select(g => (Rc: g.Key, N: g.Count()))
            .OrderByDescending(x => x.N)
            .ToList();
        var cmdStatusOptions = new StringBuilder();
        foreach (var (rc, n) in rcCounter)
            cmdStatusOptions.Append($"<option value=\"{Esc(rc)}\">{Esc(rc)} ({n})</option>\n");

        int nonOkCount = commands.Count(c => c.Status != "OK");
        int noEvtCount = commands.Count(c => !c.HasEvents);

        var cmdRows = new StringBuilder();
        foreach (var c in commands) cmdRows.Append(RenderCmdRow(c));

        var evtRows = new StringBuilder();
        foreach (var e in events) evtRows.Append(RenderEvtRow(e));

        var almRows = new StringBuilder();
        foreach (var a in alarms) almRows.Append(RenderAlmRow(a));

        var html = Template
            .Replace("{{log_name}}", Esc(Path.GetFileName(logPath)))
            .Replace("{{total}}", messages.Count.ToString())
            .Replace("{{cmd_count}}", commands.Count.ToString())
            .Replace("{{evt_count}}", events.Count.ToString())
            .Replace("{{alm_count}}", alarms.Count.ToString())
            .Replace("{{fail_count}}", nonOkCount.ToString())
            .Replace("{{no_evt_count}}", noEvtCount.ToString())
            .Replace("{{cmd_type_options}}", cmdTypeOptions.ToString())
            .Replace("{{cmd_status_options}}", cmdStatusOptions.ToString())
            .Replace("{{cmd_rows}}", cmdRows.ToString())
            .Replace("{{evt_rows}}", evtRows.ToString())
            .Replace("{{alm_rows}}", almRows.ToString())
            .Replace("{{type_rows}}", typeRows.ToString())
            .Replace("{{cmd_type_rows}}", cmdTypeRows.ToString());

        File.WriteAllText(outPath, html, Encoding.UTF8);
    }

    private static string RenderCmdRow(Command c)
    {
        var badgeCls = c.Status == "OK" ? "OK"
                     : c.Status == "NO_reply" ? "NO_reply" : "RC";
        var typeBadge = c.Type == "TRANSFER" ? "TRANSFER"
                      : c.Type == "CANCEL" ? "CANCEL" : "cmd";
        var path = (c.Source.Length > 0 || c.Dest.Length > 0)
            ? $"<span class=\"path\">{Esc(c.Source)} → {Esc(c.Dest)}</span>"
            : "";

        string eventsHtml;
        string noEventsAttr;
        string rowClass;
        if (c.HasEvents)
        {
            var sb = new StringBuilder("<ul class=\"events-list\">");
            foreach (var (t, cid, lbl) in c.Events)
                sb.Append($"<li>{Esc(t)} CEID={Esc(cid)} {Esc(lbl)}</li>");
            sb.Append("</ul>");
            eventsHtml = sb.ToString();
            noEventsAttr = "";
            rowClass = "";
        }
        else
        {
            eventsHtml = "<span class=\"badge no-events\">无关联事件</span>";
            noEventsAttr = " data-no-events=\"1\"";
            rowClass = " class=\"row-no-events\"";
        }

        var title = $"{c.Time} {c.Type} {c.CmdId} (SysID={c.SysId})";
        return "<tr" + rowClass +
               $" data-raw=\"{Esc(c.Raw)}\" data-title=\"{Esc(title)}\"" +
               $" data-type=\"{Esc(c.Type)}\" data-status=\"{Esc(c.Status)}\"" +
               noEventsAttr + ">" +
               $"<td class=\"mono\">{Esc(c.Time)}</td>" +
               $"<td><span class=\"badge {typeBadge}\">{Esc(c.Type)}</span></td>" +
               $"<td class=\"mono cmd-id\">{Esc(c.CmdId)}</td>" +
               $"<td class=\"carrier\">{Esc(c.Carrier)}</td>" +
               $"<td>{path}</td>" +
               $"<td>{Esc(c.Priority)}</td>" +
               $"<td><span class=\"badge {badgeCls}\">{Esc(c.Status)}</span></td>" +
               $"<td class=\"mono\">{Esc(c.AckTime)}</td>" +
               $"<td>{eventsHtml}</td>" +
               $"<td class=\"mono\">{c.SysId}</td>" +
               "</tr>\n";
    }

    private static string RenderEvtRow(EventRecord e)
    {
        var vars = string.Join("; ", e.Vars);
        var title = $"{e.Time} S6F11 CEID={e.Ceid} (SysID={e.SysId})";
        return $"<tr data-raw=\"{Esc(e.Raw)}\" data-title=\"{Esc(title)}\">" +
               $"<td class=\"mono\">{Esc(e.Time)}</td>" +
               $"<td class=\"mono\">{Esc(e.Ceid)}</td>" +
               $"<td>{Esc(e.Label)}</td>" +
               $"<td class=\"mono\">{Esc(e.RptId)}</td>" +
               $"<td class=\"mono\">{Esc(vars)}</td>" +
               $"<td class=\"mono\">{e.SysId}</td>" +
               "</tr>\n";
    }

    private static string RenderAlmRow(AlarmRecord a)
    {
        var title = $"{a.Time} S5F1 ALID={a.Alid} (SysID={a.SysId})";
        return $"<tr data-raw=\"{Esc(a.Raw)}\" data-title=\"{Esc(title)}\">" +
               $"<td class=\"mono\">{Esc(a.Time)}</td>" +
               $"<td class=\"mono\">{Esc(a.Alcd)}</td>" +
               $"<td class=\"mono\">{Esc(a.Alid)}</td>" +
               $"<td>{Esc(a.Altx)}</td>" +
               $"<td class=\"mono\">{a.SysId}</td>" +
               "</tr>\n";
    }

    /// <summary>HTML 转义：& < > " '</summary>
    public static string Esc(object? s)
    {
        var str = s?.ToString() ?? "";
        if (str.Length == 0) return "";
        var sb = new StringBuilder(str.Length);
        foreach (var c in str)
        {
            switch (c)
            {
                case '<': sb.Append("&lt;"); break;
                case '>': sb.Append("&gt;"); break;
                case '&': sb.Append("&amp;"); break;
                case '"': sb.Append("&quot;"); break;
                case '\'': sb.Append("&#39;"); break;
                default: sb.Append(c); break;
            }
        }
        return sb.ToString();
    }
}