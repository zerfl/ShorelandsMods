"""Turns guide.md into one self-contained HTML page: build_html.py guide.md out.html [--release X.Y.Z]

Beside the guide it reads api.txt (the function list, see update_api.py) and ../CHANGELOG.md. With --release it fails
unless both describe that version.

Only the Markdown the guide uses: # headings with {#id} or {#id since=0.5.0}, paragraphs, - and 1. lists (one level,
- [ ] checkboxes), > notes, | tables |, ``` fences (words after the language, like sample=x file=y, name the sample and
are not shown), `code`, **bold**, *italic*, [links](#id). A line of its own: [GROUP Title] starts a group of ## sections
in the contents, [NEWS] is the box with the latest version, [API] every function, [CHANGELOG] every version.
"""
import datetime
import html
import os
import re
import sys

CSS = """
:root { color-scheme: light dark; --bg: #fbfaf7; --fg: #1d1f21; --muted: #5b6168; --line: #dcd8cf; --code: #f0ede6; --note: #eef5fb;
  --noteline: #9cc3e4; --link: #1f5f99; --new: #1c6b3c; --newbg: #e3f3e8; --newline: #9fd0b0; }
@media (prefers-color-scheme: dark) {
  :root { --bg: #1b1d20; --fg: #e6e3dc; --muted: #a3a8ae; --line: #3a3d42; --code: #26292d; --note: #1f2a33;
    --noteline: #3f6c8f; --link: #8cc4f2; --new: #8fdcab; --newbg: #1d2f25; --newline: #3d6b4e; }
}
html { background: var(--bg); scroll-padding-top: 1em; }
body { color: var(--fg); background: var(--bg); font: 17px/1.6 "Segoe UI", system-ui, sans-serif; margin: 0; }
main { max-width: 48em; margin: 0 auto; padding: 1.5em 16px 4em; }
h1 { font-size: 2em; margin: 0.2em 0 0.4em; line-height: 1.25; }
h2 { font-size: 1.45em; margin-top: 2.2em; padding-top: 0.6em; border-top: 1px solid var(--line); }
h3 { font-size: 1.15em; margin-top: 1.8em; }
a { color: var(--link); }
a.anchor { margin-left: 0.35em; color: var(--muted); text-decoration: none; opacity: 0; font-weight: normal; }
:is(h2, h3, .fn):hover a.anchor, a.anchor:focus { opacity: 1; }
code { font: 0.9em Consolas, "Cascadia Mono", monospace; background: var(--code); padding: 0.1em 0.3em;
  border-radius: 3px; overflow-wrap: anywhere; }
a.ref { color: inherit; text-decoration: underline dotted var(--muted); text-underline-offset: 0.2em; }
a.ref:hover { color: var(--link); }
pre { position: relative; background: var(--code); padding: 0.8em 1em; border-radius: 6px; overflow-x: auto;
  line-height: 1.45; }
pre code { background: none; padding: 0; font-size: 0.88em; overflow-wrap: normal; }
pre .file { display: block; color: var(--muted); font-size: 0.8em; margin-bottom: 0.4em; }
.sample { position: relative; }
.sample button { position: absolute; top: 0.5em; right: 0.5em; }
button { font: 0.8em "Segoe UI", system-ui, sans-serif; color: var(--fg); background: var(--bg);
  border: 1px solid var(--line); border-radius: 5px; padding: 0.25em 0.7em; cursor: pointer; }
blockquote { margin: 1em 0; padding: 0.6em 1em; background: var(--note); border-left: 4px solid var(--noteline);
  border-radius: 0 6px 6px 0; }
blockquote p { margin: 0.3em 0; }
table { border-collapse: collapse; margin: 1em 0; display: block; overflow-x: auto; }
th, td { border: 1px solid var(--line); padding: 0.35em 0.6em; text-align: left; vertical-align: top; }
th { background: var(--code); }
li { margin: 0.25em 0; }
ul.checks { list-style: none; padding-left: 0.4em; }
.since { display: inline-block; font: 600 0.75rem/1.5 "Segoe UI", system-ui, sans-serif; color: var(--muted);
  border: 1px solid var(--line); border-radius: 1em; padding: 0 0.6em; margin-left: 0.5em; vertical-align: middle;
  white-space: nowrap; }
.since.new { color: var(--new); background: var(--newbg); border-color: var(--newline); }
.news { background: var(--newbg); border: 1px solid var(--newline); border-radius: 8px; padding: 0.8em 1.2em; margin: 1.5em 0; }
.news h2 { font-size: 1.15em; margin: 0; padding: 0; border: 0; }
.news ul { margin: 0.5em 0; padding-left: 1.2em; }
.news p { margin: 0.4em 0; }
details.version { border-top: 1px solid var(--line); padding: 0.6em 0; }
details.version summary { cursor: pointer; font-weight: 600; font-size: 1.1em; }
details.version summary small { color: var(--muted); font-weight: normal; }
details.version h4 { margin: 1em 0 0.3em; }
.filter { display: flex; flex-wrap: wrap; gap: 0.6em 1.2em; align-items: center; margin: 1em 0; }
.filter input[type=search] { flex: 1 1 14em; font: inherit; color: inherit; background: var(--code);
  border: 1px solid var(--line); border-radius: 6px; padding: 0.35em 0.7em; }
.fn { border-top: 1px solid var(--line); padding: 0.6em 0; }
.fn p { margin: 0.3em 0 0; overflow-wrap: anywhere; }
.fn .sig { font-weight: 600; background: none; padding: 0; }
.fn .see { display: block; color: var(--muted); font-size: 0.9em; }
[hidden] { display: none !important; }

nav.toc { font-size: 0.92em; line-height: 1.4; }
nav.toc .group { margin: 1.1em 0 0.2em; color: var(--muted); font-size: 0.85em; font-weight: 600; }
nav.toc ul { list-style: none; margin: 0; padding: 0; }
nav.toc li { margin: 0; }
nav.toc a { display: block; color: var(--fg); text-decoration: none; padding: 0.25em 0.6em; border-radius: 5px; }
nav.toc a:hover { background: var(--code); }
nav.toc a.here { background: var(--code); color: var(--link); font-weight: 600; }
nav.toc ul ul { margin: 0.1em 0 0.4em 0.6em; border-left: 1px solid var(--line); padding-left: 0.4em; }
nav.toc .dot { display: inline-block; width: 0.5em; height: 0.5em; border-radius: 50%; background: var(--new);
  margin-left: 0.45em; vertical-align: 0.1em; }
nav.toc .about { display: block; color: var(--muted); padding: 0 0.6em; font-size: 0.9em; }
nav.toc .title { font-weight: 600; font-size: 1.05em; }
#menu { display: none; }
.js nav.toc li:not(.open) > ul { display: none; }
@media (min-width: 1080px) {
  nav.toc { position: fixed; top: 0; left: 0; bottom: 0; width: 17em; box-sizing: border-box; overflow-y: auto;
    padding: 1.2em 0.8em 2em; border-right: 1px solid var(--line); overscroll-behavior: contain; }
  main { margin-left: max(18em, calc(50vw - 24em)); margin-right: 16px; }
}
@media (max-width: 1079.98px) {
  nav.toc { max-width: 52em; margin: 0 auto; padding: 1em 16px; }
  .js nav.toc { display: none; position: fixed; inset: 0; z-index: 2; max-width: none; background: var(--bg);
    overflow-y: auto; padding-bottom: 5em; }
  .js.menu nav.toc { display: block; }
  .js.menu { overflow: hidden; }
  .js #menu { display: block; position: fixed; right: 16px; bottom: 16px; z-index: 3; font-size: 0.95em;
    padding: 0.55em 1.1em; border-radius: 2em; background: var(--link); color: var(--bg); border: 0;
    box-shadow: 0 2px 10px rgb(0 0 0 / 0.3); }
}
@media print { nav.toc, #menu, .sample button, .filter { display: none !important; } main { margin: 0; max-width: none; } }
"""

JS = """
(function () {
  var root = document.documentElement, menu = document.getElementById("menu"), nav = document.querySelector("nav.toc");
  root.classList.add("js");
  function shut() { root.classList.remove("menu"); menu.textContent = "Contents"; menu.setAttribute("aria-expanded", "false"); }
  menu.onclick = function () {
    if (root.classList.contains("menu")) return shut();
    root.classList.add("menu"); menu.textContent = "Close"; menu.setAttribute("aria-expanded", "true");
  };
  nav.addEventListener("click", function (e) { if (e.target.closest("a")) shut(); });
  addEventListener("keydown", function (e) { if (e.key === "Escape") shut(); });

  var links = {}, heads = [], here = null, waiting = false;
  nav.querySelectorAll("a").forEach(function (a) {
    var h = document.getElementById(a.hash.slice(1));
    if (h) { links[h.id] = a; heads.push(h); }
  });
  function mark() {
    waiting = false;
    var now = null, end = innerHeight + scrollY >= document.body.scrollHeight - 2;
    heads.forEach(function (h) { if (h.offsetParent && (h.getBoundingClientRect().top < 48 || end)) now = h; });
    if (now === here) return;
    if (here) links[here.id].classList.remove("here");
    nav.querySelectorAll("li.open").forEach(function (li) { li.classList.remove("open"); });
    here = now;
    if (!here) return;
    var a = links[here.id];
    a.classList.add("here");
    for (var li = a.closest("li"); li; li = li.parentElement.closest("li")) li.classList.add("open");
    var r = a.getBoundingClientRect();
    if (r.top < 60 || r.bottom > innerHeight - 60) nav.scrollTop += r.top - innerHeight / 2;
  }
  function soon() { if (!waiting) { waiting = true; requestAnimationFrame(mark); } }
  addEventListener("scroll", soon, { passive: true });
  addEventListener("resize", soon);

  var find = document.getElementById("find"), fresh = document.getElementById("fresh");
  function filter() {
    var words = find.value.toLowerCase().split(/\\s+/).filter(Boolean), shown = 0;
    document.querySelectorAll(".fngroup").forEach(function (g) {
      var any = false, title = g.dataset.title;
      g.querySelectorAll(".fn").forEach(function (f) {
        var text = title + " " + f.textContent.toLowerCase();
        f.hidden = fresh.checked && !f.querySelector(".since.new") || !words.every(function (w) { return text.includes(w); });
        if (!f.hidden) { any = true; shown++; }
      });
      g.hidden = !any;
    });
    document.getElementById("none").hidden = shown > 0;
    soon();
  }
  find.oninput = fresh.onchange = filter;
  document.querySelector(".filter").hidden = false;

  // A link to something folded or filtered away shows it first.
  function reveal() {
    var t = location.hash && document.getElementById(decodeURIComponent(location.hash.slice(1)));
    if (!t) return;
    if (t.closest("[hidden]")) { find.value = ""; fresh.checked = false; filter(); }
    var d = t.closest("details");
    if (d) d.open = true;
    t.scrollIntoView();
  }
  addEventListener("hashchange", reveal);
  reveal();
  mark();

  document.querySelectorAll(".sample").forEach(function (s) {
    var b = document.createElement("button");
    b.textContent = "Copy";
    b.onclick = function () {
      var code = s.querySelector("code"), done = function () {
        b.textContent = "Copied";
        setTimeout(function () { b.textContent = "Copy"; }, 1500);
      };
      function select() { getSelection().selectAllChildren(code); if (document.execCommand("copy")) done(); }
      if (navigator.clipboard) navigator.clipboard.writeText(code.textContent + "\\n").then(done, select); else select();
    };
    s.appendChild(b);
  });
})();
"""


class Page:
    """What inline() and the headings need to know: the functions, the latest version, where names are explained."""

    def __init__(self, api, latest):
        self.api = api
        self.names = {f["name"] for _, fns in api for f in fns}
        self.latest = latest
        self.explained = {}  # function name -> (id, title) of the first section that has it in code
        self.toc = []  # [group, [[id, text, since, [(id, text, since), ...]], ...]]

    def badge(self, since):
        if not since:
            return ""
        new = since == self.latest
        return '<span class="since%s">%s %s</span>' % (" new" if new else "", "new in" if new else "since", since)


def inline(text, page=None):
    out, parts = [], re.split(r"(`[^`]+`)", text)
    for p in parts:
        if p.startswith("`") and p.endswith("`") and len(p) > 1:
            code = "<code>" + html.escape(p[1:-1]) + "</code>"
            m = re.match(r"`(\w+)(\(|`)", p)
            if page and m and m.group(1) in page.names:
                code = '<a class="ref" href="#fn-%s">%s</a>' % (m.group(1), code)
            out.append(code)
            continue
        p = html.escape(p, quote=False)
        p = re.sub(r"\*\*(.+?)\*\*", r"<strong>\1</strong>", p)
        p = re.sub(r"(?<![\w*])\*(?!\s)(.+?)(?<!\s)\*(?![\w*])", r"<em>\1</em>", p)
        p = re.sub(r"\[([^\]]+)\]\(([^)\s]+)\)", r'<a href="\2">\1</a>', p)
        out.append(p)
    return "".join(out)


def heading(line):
    m = re.match(r"(#+)\s+(.*?)\s*(?:\{#([\w-]+)(?:\s+since=([\d.]+))?\})?$", line)
    level, text, hid, since = len(m.group(1)), m.group(2), m.group(3), m.group(4)
    if not hid:
        hid = re.sub(r"[^a-z0-9]+", "-", text.lower()).strip("-")
    return level, text, hid, since


def head_html(level, text, hid, badge=""):
    anchor = '<a class="anchor" href="#%s" aria-label="Link to this section">#</a>' % hid if level > 1 else ""
    return '<h%d id="%s">%s%s%s</h%d>' % (level, hid, inline(text), badge, anchor, level)


def fence_attrs(info):
    words = info.split()
    lang = words[0] if words and "=" not in words[0] else ""
    attrs = dict(re.findall(r'(\w+)=("[^"]*"|\S+)', info))
    return lang, {k: v.strip('"') for k, v in attrs.items()}


def convert(lines, page, news=None):
    """The HTML blocks of these lines. news: the versions, for the generated parts of the guide itself."""
    body = []
    section = None
    i = 0

    def explain(text):
        if section:
            for name in re.findall(r"\b\w+\b", " ".join(re.findall(r"`([^`]+)`", text))):
                if name in page.names:
                    page.explained.setdefault(name, section)

    def listed(hid, text, since=None, level=2):
        if level == 2:
            page.toc[-1][1].append([hid, text, since, []])
        else:
            page.toc[-1][1][-1][3].append((hid, text, since))

    def para_until(start):
        j = start
        while j < len(lines) and lines[j].strip() and not re.match(r"(#|```|>|\||- |\d+\. )", lines[j]):
            j += 1
        return j

    while i < len(lines):
        line = lines[i]
        special = re.fullmatch(r"\[(GROUP|NEWS|API|CHANGELOG)(?: (.+))?\]", line.strip())
        if not line.strip():
            i += 1
        elif special:
            what = special.group(1)
            if what == "GROUP":
                page.toc.append([special.group(2), []])
            elif what == "API":
                listed("api", "Every function and callback")
                for title, _ in page.api:
                    listed(group_id(title), title, None, 3)
                body.append("\0API\0")
            elif what == "CHANGELOG":
                listed("news", "What changed, by version")
                body.append("\0CHANGELOG\0")
            else:
                body.append("\0" + what + "\0")
            i += 1
        elif line.startswith("```"):
            lang, attrs = fence_attrs(line[3:])
            j = i + 1
            while not lines[j].startswith("```"):
                j += 1
            code = "\n".join(lines[i + 1 : j])
            label = '<span class="file">' + html.escape(attrs["file"]) + "</span>" if "file" in attrs else ""
            block = "<pre>" + label + "<code>" + html.escape(code, quote=False) + "</code></pre>"
            body.append('<div class="sample">' + block + "</div>" if "file" in attrs else block)
            i = j + 1
        elif line.startswith("#"):
            level, text, hid, since = heading(line)
            if news is None:
                body.append("<h4>" + inline(text, page) + "</h4>")
            else:
                if level in (2, 3):
                    section = (hid, text)
                    listed(hid, text, since, level)
                body.append(head_html(level, text, hid, page.badge(since)))
            i += 1
        elif line.startswith(">"):
            j = i
            quoted = []
            while j < len(lines) and lines[j].startswith(">"):
                quoted.append(lines[j][1:].strip())
                j += 1
            explain(" ".join(quoted))
            body.append("<blockquote><p>" + inline(" ".join(quoted), page) + "</p></blockquote>")
            i = j
        elif line.startswith("|"):
            rows = []
            while i < len(lines) and lines[i].startswith("|"):
                rows.append([c.strip() for c in lines[i].strip().strip("|").split("|")])
                i += 1
            head, rest = rows[0], [r for r in rows[1:] if not all(re.fullmatch(r":?-+:?", c) for c in r)]
            t = "<table><tr>" + "".join("<th>" + inline(c) + "</th>" for c in head) + "</tr>"
            for r in rest:
                t += "<tr>" + "".join("<td>" + inline(c, page) + "</td>" for c in r) + "</tr>"
            body.append(t + "</table>")
        elif re.match(r"(- |\d+\. )", line):
            ordered = not line.startswith("- ")
            items = []
            while i < len(lines) and re.match(r"(- |\d+\. )", lines[i]):
                text = re.sub(r"^(- |\d+\. )", "", lines[i])
                i += 1
                while i < len(lines) and lines[i].startswith("  ") and lines[i].strip():
                    text += " " + lines[i].strip()
                    i += 1
                items.append(text)
                explain(text)
            checks = all(t.startswith("[ ] ") for t in items)
            if checks:
                items = ["&#9744; " + inline(t[4:], page) for t in items]
            else:
                items = [inline(t, page) for t in items]
            tag = "ol" if ordered else "ul"
            cls = ' class="checks"' if checks else ""
            body.append("<%s%s>" % (tag, cls) + "".join("<li>" + t + "</li>" for t in items) + "</%s>" % tag)
        else:
            j = para_until(i)
            if j == i:
                j = i + 1
            text = " ".join(l.strip() for l in lines[i:j])
            explain(text)
            body.append("<p>" + inline(text, page) + "</p>")
            i = j
    return body


# ---- the generated parts ----


def group_id(title):
    return "api-" + re.sub(r"[^a-z0-9]+", "-", title.lower()).strip("-")


def read_api(text):
    """api.txt: its version and [(group, [{name, sig, doc, since}, ...]), ...]."""
    version = re.match(r"-- ShorelandsMods (\d+\.\d+\.\d+)", text).group(1)
    groups = []
    for line in text.split("\n\n", 1)[1].split("\n"):
        if line.startswith("-- "):
            groups.append((line[3:].strip(), []))
        elif line.strip():
            m = re.match(r"(?P<sig>(?P<name>\w+)(?:<\w+>)?\(.*?)  -- (?P<doc>.*?)(?: @(?P<since>\d+\.\d+\.\d+))?$", line)
            if not m:
                raise SystemExit("api.txt: cannot read the line: " + line)
            groups[-1][1].append(m.groupdict())
    return version, groups


def read_changelog(text):
    """[(version, date, lines), ...], the latest first."""
    parts = re.split(r"^## \[(.+?)\] - (.+)$", text, flags=re.M)[1:]
    return [(parts[k], parts[k + 1].strip(), parts[k + 2].strip("\n").split("\n")) for k in range(0, len(parts), 3)]


def nice_date(date):
    try:
        d = datetime.date.fromisoformat(date)
    except ValueError:
        return date
    return "%d %s" % (d.day, d.strftime("%B %Y"))


def api_html(page):
    out = [
        head_html(2, "Every function and callback", "api"),
        "<p>Everything a Lua mod can call, and every callback the game calls (the names that start with <code>On</code>), "
        "as in <code>mods/_api.txt</code>. How to read a line: "
        '<a href="#reference">Reading _api.txt and _names.txt</a>.</p>',
        '<div class="filter" hidden><input type="search" id="find" placeholder="Search: koi, window, chat ..." '
        'aria-label="Search the functions"><label><input type="checkbox" id="fresh"> Only new in %s</label></div>'
        '<p id="none" hidden>No function matches. Try a word for what you want to do, like wallet or sound.</p>'
        % page.latest,
    ]
    for title, fns in page.api:
        out.append('<div class="fngroup" data-title="%s">' % html.escape(title.lower()))
        out.append(head_html(3, title, group_id(title)))
        for f in fns:
            see = page.explained.get(f["name"])
            out.append(
                '<div class="fn" id="fn-%s"><code class="sig">%s</code>%s<a class="anchor" href="#fn-%s" '
                'aria-label="Link to this function">#</a><p>%s%s</p></div>'
                % (
                    f["name"],
                    html.escape(f["sig"], quote=False),
                    page.badge(f["since"]),
                    f["name"],
                    html.escape(f["doc"], quote=False),
                    '<span class="see">In the guide: <a href="#%s">%s</a>.</span>' % (see[0], inline(see[1])) if see else "",
                )
            )
        out.append("</div>")
    return "\n".join(out)


def news_html(page, versions):
    """The box at the top: the latest version's additions, each linked to the section that explains it."""
    version, date, lines = versions[0]
    text = "\n".join(lines)
    items = []
    for item in re.split(r"^- ", text, flags=re.M)[1:]:
        title = re.match(r"\*\*(.+?)\.?\*\*", item)
        if not title:
            continue
        names = [n for n in re.findall(r"`(\w+)\b", item) if n in page.names]
        target = next((page.explained[n][0] for n in names if n in page.explained), "examples" if "example" in item[:60] else "v-" + version)
        items.append('<li><a href="#%s">%s</a></li>' % (target, inline(title.group(1))))
    return (
        '<section class="news" aria-labelledby="new"><h2 id="new">New in ShorelandsMods %s <small>(%s)</small></h2><ul>%s</ul>'
        '<p><a href="#v-%s">Everything that changed</a>, or <a href="#api">the function list</a>, where you can show only what is new.</p></section>'
        % (version, nice_date(date), "".join(items), version)
    )


def changelog_html(page, versions):
    out = [
        head_html(2, "What changed, by version", "news"),
        "<p>If your mod uses something new in a version, say so in its <code>mod.xml</code> with <code>needs_host</code>: see "
        '<a href="#versions">Versions</a>.</p>',
    ]
    for k, (version, date, lines) in enumerate(versions):
        out.append(
            '<details class="version" id="v-%s"%s><summary>%s <small>%s</small></summary>%s</details>'
            % (version, " open" if k == 0 else "", version, nice_date(date), "\n".join(convert(lines, page)))
        )
    return "\n".join(out)


def toc_html(page, title):
    new = lambda since: '<span class="dot" title="new in %s"></span>' % since if since == page.latest else ""
    out = ['<nav class="toc" aria-label="Contents"><a class="title" href="#top">%s</a>' % html.escape(title)]
    out.append('<span class="about">for ShorelandsMods %s</span><a href="#new">What is new</a>' % page.latest)
    for group, sections in page.toc:
        out.append('<div class="group">%s</div><ul>' % html.escape(group))
        for hid, text, since, subs in sections:
            fresh = since if since == page.latest else next((s for _, _, s in subs if s == page.latest), None)
            out.append('<li><a href="#%s">%s%s</a>' % (hid, inline(text), new(fresh)))
            if subs:
                out.append("<ul>")
                out.extend('<li><a href="#%s">%s%s</a></li>' % (h, inline(t), new(s)) for h, t, s in subs)
                out.append("</ul>")
            out.append("</li>")
        out.append("</ul>")
    return "".join(out) + "</nav>"


def check(page, body):
    """Every link inside the page has its target, and no id is there twice."""
    ids = re.findall(r'\bid="([^"]+)"', body)
    twice = sorted({i for i in ids if ids.count(i) > 1})
    lost = sorted({h for h in re.findall(r'href="#([^"]+)"', body) if h not in ids})
    if twice or lost:
        raise SystemExit("guide: ids there twice: %s; links to nothing: %s" % (twice, lost))


def build(src, release=None):
    here = os.path.dirname(os.path.abspath(src))
    read = lambda *p: open(os.path.join(here, *p), encoding="utf-8").read()
    api_version, api = read_api(read("api.txt"))
    versions = read_changelog(read("..", "CHANGELOG.md"))
    if release and not api_version == versions[0][0] == release:
        raise SystemExit(
            "guide: releasing %s, but api.txt is of %s (guide/update_api.py) and CHANGELOG.md starts with %s"
            % (release, api_version, versions[0][0])
        )
    page = Page(api, versions[0][0])
    md = read(os.path.basename(src)).split("\n")
    title = heading(next(l for l in md if l.startswith("# ")))[1]
    blocks = convert(md, page, versions)
    made = {
        "\0NEWS\0": lambda: news_html(page, versions),
        "\0API\0": lambda: api_html(page),
        "\0CHANGELOG\0": lambda: changelog_html(page, versions),
    }
    main = "\n".join(made[b]() if b in made else b for b in blocks)
    body = (
        toc_html(page, title)
        + '\n<button id="menu" type="button" aria-expanded="false">Contents</button>\n<main id="top">\n'
        + main
        + "\n</main>\n"
    )
    check(page, body)
    return (
        '<!doctype html>\n<html lang="en"><head><meta charset="utf-8">'
        '<meta name="viewport" content="width=device-width, initial-scale=1">'
        "<title>" + html.escape(title) + "</title><style>" + CSS + "</style></head>\n<body>\n" + body
        + "<script>" + JS + "</script>\n</body></html>\n"
    )


if __name__ == "__main__":
    src, dst = sys.argv[1], sys.argv[2]
    out = build(src, sys.argv[4] if sys.argv[3:4] == ["--release"] else None)
    with open(dst, "w", encoding="utf-8", newline="\r\n") as f:
        f.write(out)
