using System.Text.RegularExpressions;
using Jint;
using Xunit;

namespace BimIt.Revit.Addin.Tests;

public sealed class AssistantMarkdownTests
{
    private static readonly string[] AllowedTags =
    [
        "p", "h4", "h5", "h6", "ul", "ol", "li", "strong", "em", "code", "pre",
        "div", "table", "thead", "tbody", "tr", "th", "td", "br"
    ];

    [Fact]
    public void Headings_bold_and_lists_render()
    {
        var html = Render("""
            # Levels
            ## Detail
            **primary** and *available*

            - Existante
            - Nouvelle construction

            1. First
            2. Second
            """);

        Assert.Contains("<h4>Levels</h4>", html, StringComparison.Ordinal);
        Assert.Contains("<h5>Detail</h5>", html, StringComparison.Ordinal);
        Assert.Contains("<strong>primary</strong>", html, StringComparison.Ordinal);
        Assert.Contains("<em>available</em>", html, StringComparison.Ordinal);
        Assert.Contains("<ul><li>Existante</li><li>Nouvelle construction</li></ul>", html, StringComparison.Ordinal);
        Assert.Contains("<ol><li>First</li><li>Second</li></ol>", html, StringComparison.Ordinal);
        AssertOnlyAllowedTags(html);
    }

    [Fact]
    public void A_pipe_table_renders_as_a_table()
    {
        var html = Render("""
            **Levels:**

            | Name | Elevation (m) | Elevation (ft) |
            | --- | --- | --- |
            | NIVEAU 1 | 12.930 | 42.421 |
            | NIVEAU 2 | 16.880 | 55.381 |

            **Phases:**

            - Existante
            - Nouvelle construction
            """);

        Assert.Contains("<thead><tr><th scope=\"col\">Name</th><th scope=\"col\">Elevation (m)</th><th scope=\"col\">Elevation (ft)</th></tr></thead>", html);
        Assert.Contains("<tbody><tr><td>NIVEAU 1</td><td>12.930</td><td>42.421</td></tr><tr><td>NIVEAU 2</td><td>16.880</td><td>55.381</td></tr></tbody>", html);
        Assert.Contains("<strong>Levels:</strong>", html, StringComparison.Ordinal);
        Assert.Contains("<li>Existante</li>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("| --- |", html, StringComparison.Ordinal);
        AssertOnlyAllowedTags(html);
    }

    [Fact]
    public void Table_headers_alignment_escaped_pipes_and_untrusted_cells_stay_in_the_closed_tag_set()
    {
        var html = Render("""
            Sheet | **Schedule** | Quantity
            :--- | :---: | ---:
            E300 | Notes \| Rooms | 2
            E301 | `</td>` <button onclick="bad">Copy</button>
            """);
        Assert.Contains("<th scope=\"col\" class=\"align-center\"><strong>Schedule</strong></th>", html);
        Assert.Contains("<td class=\"align-center\">Notes | Rooms</td><td class=\"align-right\">2</td>", html);
        Assert.Contains("<code>&lt;/td&gt;</code> &lt;button onclick=&quot;bad&quot;&gt;Copy&lt;/button&gt;", html);
        Assert.Contains("<td class=\"align-right\"></td>", html);
        AssertOnlyAllowedTags(html);
    }

    [Fact]
    public void Inline_and_fenced_code_are_escaped()
    {
        var html = Render("""
            Use `a < b` in the reply.

            ```
            </code></pre><script>alert(1)</script>
            ```
            """);

        Assert.Contains("<code>a &lt; b</code>", html, StringComparison.Ordinal);
        Assert.Contains("<pre><code>&lt;/code&gt;&lt;/pre&gt;&lt;script&gt;alert(1)&lt;/script&gt;</code></pre>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
        AssertOnlyAllowedTags(html);
    }

    [Fact]
    public void Raw_script_remains_text()
    {
        var html = Render("<script>alert(1)</script>");

        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        AssertOnlyAllowedTags(html);
    }

    [Fact]
    public void Active_markup_and_handlers_cannot_be_created()
    {
        var html = Render("""
            <img src=x onerror="alert(1)">
            <iframe src="https://example.invalid"></iframe>
            <form action="https://example.invalid"></form>
            <a href="javascript:alert(1)">open</a>
            [open](javascript:alert(1))
            ![chart](https://example.invalid/a.png)
            """);

        Assert.Contains("&lt;img src=x onerror=&quot;alert(1)&quot;&gt;", html, StringComparison.Ordinal);
        Assert.Contains("&lt;iframe src=&quot;https://example.invalid&quot;&gt;", html, StringComparison.Ordinal);
        Assert.Contains("&lt;form action=&quot;https://example.invalid&quot;&gt;", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<img", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<iframe", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<form", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<a ", html, StringComparison.OrdinalIgnoreCase);
        var link = Render("[open](https://example.invalid/path)\n![chart](https://example.invalid/a.png)");
        Assert.Equal("<p>open<br>chart</p>", link);
        Assert.Contains("[open](javascript:alert(1))", Render("[open](javascript:alert(1))"), StringComparison.Ordinal);
        AssertOnlyAllowedTags(html);
    }

    [Fact]
    public void Malformed_markup_stays_readable()
    {
        var html = Render("**Levels\nNIVEAU_1 stays intact");

        Assert.Contains("**Levels", html, StringComparison.Ordinal);
        Assert.Contains("NIVEAU_1 stays intact", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<em>", html, StringComparison.Ordinal);
        Assert.Contains("<p>", html, StringComparison.Ordinal);
        AssertOnlyAllowedTags(html);
    }

    [Fact]
    public void Shell_policy_and_activity_surface_stay_unchanged()
    {
        var root = RepoRoot();
        var page = File.ReadAllText(Path.Combine(root, "src", "BimIt.Revit.Addin", "Assistant", "Ui", "index.html"));
        var script = File.ReadAllText(Path.Combine(root, "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.js"));
        var approval = File.ReadAllText(Path.Combine(root, "src", "BimIt.Revit.Addin", "Approval", "Ui", "index.html"));
        var policy = File.ReadAllText(Path.Combine(root, "src", "BimIt.Revit.Addin", "Assistant", "AssistantShellPolicy.cs"));

        Assert.Contains(
            "default-src 'none'; style-src 'self'; script-src 'self'; img-src 'self' data:",
            page,
            StringComparison.Ordinal);
        // PR #142 added a cache-busting query (assistant-markdown.js?rev=...). The renderer must still be
        // one local, same-origin script under the CSP above.
        Assert.Single(Regex.Matches(page, "<script src=\"assistant-markdown\\.js(\\?rev=[A-Za-z0-9.\\-]+)?\"></script>"));
        Assert.DoesNotContain("assistant-markdown.js", approval, StringComparison.Ordinal);
        Assert.Contains("public const bool HostObjectsAllowed = false;", policy, StringComparison.Ordinal);
        Assert.Contains("public const bool DevToolsEnabled = false;", policy, StringComparison.Ordinal);
        Assert.Contains("public static bool BlockNewWindow => true;", policy, StringComparison.Ordinal);
        Assert.Contains("activityCard(status.activities, messages.length, diagnostic)", script, StringComparison.Ordinal);
        Assert.Contains("<p class=\"used\">${escapeHtml(message.used)}</p>", script, StringComparison.Ordinal);
        Assert.Contains("renderAssistantMarkdown(message.body || \"\")", script, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(script, "renderAssistantMarkdown\\("));
        Assert.Contains("<p class=\"plain\">${escapeHtml(message.body || \"\")}</p>", script, StringComparison.Ordinal);
        Assert.Contains("id=\"approval-approve\"", script, StringComparison.Ordinal);
        Assert.Contains("id=\"approval-reject\"", script, StringComparison.Ordinal);
        Assert.Contains("id=\"approval-details-toggle\"", script, StringComparison.Ordinal);
        Assert.Contains("escapeHtml(summary)", script, StringComparison.Ordinal);
        Assert.Contains("function renderPlacement", script, StringComparison.Ordinal);
        Assert.Contains("function renderPattern", script, StringComparison.Ordinal);
        Assert.DoesNotContain("innerHTML = message.body", script, StringComparison.Ordinal);
    }

    [Fact]
    public void Model_text_cannot_manufacture_an_approval_card()
    {
        var html = Render("<section class=\"approval\"><button id=\"approval-approve\">Approve</button></section>\n**Approve**");

        Assert.DoesNotContain("<button", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("class=\"approval\"", html, StringComparison.Ordinal);
        Assert.Contains("&lt;button id=&quot;approval-approve&quot;&gt;Approve&lt;/button&gt;", html, StringComparison.Ordinal);
        Assert.Contains("<strong>Approve</strong>", html, StringComparison.Ordinal);
        AssertOnlyAllowedTags(html);
    }

    private static void AssertOnlyAllowedTags(string html)
    {
        foreach (Match match in Regex.Matches(html, @"<([A-Za-z0-9]+)([^>]*)>", RegexOptions.CultureInvariant))
        {
            var tag = match.Groups[1].Value;
            Assert.Contains(tag, AllowedTags, StringComparer.OrdinalIgnoreCase);
            var attributes = match.Groups[2].Value;
            if (string.Equals(tag, "div", StringComparison.OrdinalIgnoreCase))
            {
                Assert.Equal(" class=\"table-scroll\" role=\"region\" aria-label=\"Response table\" tabindex=\"0\"", attributes);
            }
            else if (tag is "th" or "td")
            {
                var scope = tag == "th" ? " scope=\"col\"" : "";
                Assert.Contains(attributes, new[] { scope, scope + " class=\"align-right\"", scope + " class=\"align-center\"" });
            }
            else
            {
                Assert.Equal("", attributes, StringComparer.Ordinal);
            }
        }
    }

    [Fact]
    public void Recorded_events_render_in_order_with_collapsed_skill_details()
    {
        var script = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.js"));
        var engine = new Engine();
        var start = script.IndexOf("function activityLabel(", StringComparison.Ordinal);
        var end = script.IndexOf("function activityCard(", StringComparison.Ordinal);
        engine.Execute(script[start..end]);
        var escape = script.IndexOf("function escapeHtml(", StringComparison.Ordinal);
        engine.Execute(script[escape..(script.IndexOf("\n}", escape, StringComparison.Ordinal) + 2)]);
        var html = engine.Evaluate("""
            activityHistory({activityLimitReached:true, activities:[
              {state:"started",label:"Reading a Skill"},
              {state:"completed",skill:{name:"demo", file:"references/a & b.md", source:"external", sha256:"abc", truncated:true}},
              {state:"started",label:"Reading a Skill"}
            ]})
            """).AsString();
        Assert.Equal(2, Regex.Matches(html, "Reading a Skill").Count);
        Assert.Contains("<summary>Activities</summary>", html, StringComparison.Ordinal);
        Assert.Contains("references/a &amp; b.md", html, StringComparison.Ordinal);
        Assert.Contains("Truncated: Yes", html, StringComparison.Ordinal);
        Assert.Contains("Recording limit reached", html, StringComparison.Ordinal);
        Assert.DoesNotContain(" open", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Normal_activity_counts_only_confirmed_distinct_skills_and_preserves_errors_and_outcomes()
    {
        var engine = Page();
        engine.Execute("""
            const start = {kind:"reading_skill",state:"started",label:"Reading a Skill"};
            const read = {kind:"reading_skill",state:"completed",label:"Read a Skill",skill:{name:"guide",file:"SKILL.md",source:"custom",sha256:"hash"}};
            const reference = {...read,skill:{...read.skill,file:"reference.md",truncated:true}};
            const model = {kind:"mcp_read",state:"completed",label:"Read Revit data"};
            const reply = {role:"error",body:"Warning",used:"Used: revit_read",activities:[start,read,start,reference,model]};
            """);
        var normal = engine.Evaluate("transcriptRow(reply, 1)").AsString();
        Assert.Contains("1 Skill consulted", normal);
        Assert.Contains("truncated", normal);
        Assert.Contains("Warning", normal);
        Assert.DoesNotContain("verified", normal);
        Assert.DoesNotContain("revit_read", normal);
        Assert.DoesNotContain("hash", normal);
        Assert.DoesNotContain("<details", normal);
        var history = engine.Evaluate("transcriptRow(reply, 1, true)").AsString();
        Assert.Contains("reference.md", history);
        Assert.Contains("hash", history);
        Assert.Contains("revit_read", history);
        Assert.Contains("Warning", history);
        Assert.Contains("turn-1", history);
        Assert.Equal("", engine.Evaluate("skillSummary({body:'I read a Skill',used:'Read skill',activities:[model]})").AsString());
        Assert.Contains("No Skill read confirmed", engine.Evaluate("skillSummary({activities:[start]})").AsString());
        Assert.Contains("unconfirmed", engine.Evaluate("skillSummary({activities:[start,read,start,{...read,skill:null}]})").AsString());
        Assert.Contains("incomplete", engine.Evaluate("skillSummary({...reply,activityLimitReached:true})").AsString());
        Assert.Contains("2 Skills consulted", engine.Evaluate("skillSummary({activities:[read,{...read,skill:{name:'other'}}]})").AsString());
        Assert.DoesNotContain("hash", engine.Evaluate("activityCard([read,start], 1, false)").AsString());
        Assert.Contains("<strong>Reading a Skill</strong>", engine.Evaluate("activityCard([read,start], 1, false)").AsString());
        Assert.Contains("<strong>Working</strong>", engine.Evaluate("activityCard([], 1, false)").AsString());
        Assert.DoesNotContain("<ul", engine.Evaluate("activityCard([read,start], 1, false)").AsString());
        Assert.Contains("hash", engine.Evaluate("activityCard([read,start], 1, true)").AsString());
        foreach (var mode in new[] { "true", "false" })
        {
            Assert.Contains("Proposition rejetée.", engine.Evaluate("transcriptRow({body:'Proposition rejetée.'},2," + mode + ")").AsString());
        }
    }

    [Fact]
    public void Skills_keep_source_identity_filters_and_selection_across_refresh_and_drop_stale_previews()
    {
        var engine = Page();
        engine.Execute("""
            const first = {id:"one",kind:"external",label:"Library",status:"ready",skillCount:1};
            const second = {...first,id:"two"};
            const offline = {...first,id:"three",status:"unavailable",skillCount:0,diagnostic:"Folder offline"};
            const item = {key:"one/guide",name:"guide",source:"external",sourceLabel:"Library",sourceId:"one",
              description:"Check levels",status:"conflict",enabled:true,sha256:"v1",files:["SKILL.md","notes.md"]};
            const other = {...item,key:"two/guide",sourceId:"two",status:"disabled",enabled:false};
            const view = {sources:[first,second,offline],skills:[item,other]};
            const list = document.getElementById("skills-list");
            const pane = document.getElementById("skill-detail");
            const sources = document.getElementById("skills-sources");
            renderSkills({view});
            """);
        var groups = engine.Evaluate("list.innerHTML").AsString();
        Assert.Contains("one/guide", groups);
        Assert.Contains("two/guide", groups);
        Assert.DoesNotContain("<details", groups);
        Assert.Contains("Folder offline", engine.Evaluate("sources.innerHTML").AsString());
        Assert.Contains("Folder offline", groups);
        Assert.Contains("Resolve", groups);
        Assert.Contains("aria-checked=\"false\"", groups);
        Assert.Equal("three", engine.Evaluate("view.sources.find(s => s.status === 'unavailable').id").AsString());
        Assert.True(engine.Evaluate("matchingSkills(view,'missing','').length === 0").AsBoolean());
        engine.Execute("""
            document.getElementById("skills-search").value = " LEVELS ";
            document.getElementById("skills-status").value = "conflict";
            selectedSkill = item.key;
            selectedFile = {index:1,sha256:"v1"};
            const detail = {key:item.key,selector:selectedFile,sha256:"v1",truncated:true,content:"<script>sample</script>"};
            renderSkills({view:{...view,detail}});
            renderSkills({view:{...view,message:"Reloaded"}});
            """);
        var filtered = engine.Evaluate("list.innerHTML").AsString();
        Assert.Contains("one/guide", filtered);
        Assert.DoesNotContain("two/guide", filtered);
        var content = engine.Evaluate("pane.innerHTML").AsString();
        Assert.Contains("data-file=\"1\" aria-pressed=\"true\"", content);
        Assert.Contains("Truncated", content);
        Assert.Contains("&lt;script&gt;sample", content);
        engine.Execute("renderSkills({view:{...view,detail},error:'Disconnected'})");
        Assert.DoesNotContain("sample", engine.Evaluate("pane.innerHTML").AsString());
        Assert.Contains("unavailable", engine.Evaluate("pane.innerHTML").AsString());
        engine.Execute("""
            selectedFile = {index:0,sha256:"v1"};
            selectedDetail = null;
            renderSkills({view:{...view,detail}});
            """);
        Assert.DoesNotContain("sample", engine.Evaluate("pane.innerHTML").AsString());
        engine.Execute("renderSkills({view:{...view,skills:[{...item,sha256:'v2'}],detail}})");
        Assert.Contains("package changed", engine.Evaluate("pane.innerHTML").AsString());
        engine.Execute("renderSkills({view:{...view,skills:[other]}})");
        Assert.Contains("unavailable", engine.Evaluate("pane.innerHTML").AsString());
    }

    [Fact]
    public void Only_completed_assistant_bodies_get_copy_controls_and_copy_the_original_markdown()
    {
        var engine = Page();
        engine.Execute("""
            const markdown = "# E301\r\n\r\n| View | Notes |\r\n| --- | --- |\r\n| **Lights** | `A` |\r\n\r\n<button>unsafe</button>";
            const messages = [{role:"user",body:"User"}, {role:"assistant",title:"Title",body:markdown,
              used:"Hidden tools",activities:[{label:"Metadata",state:"completed"}]}];
            const feedback = {};
            let click, reset;
            const control = {dataset:{copyTurn:"1"}, nextElementSibling:feedback,
              addEventListener(name, handler) { if (name === "click") click = handler; }};
            timeline.querySelectorAll = selector => selector === "button[data-copy-turn]" ? [control] : [];
            const writes = [];
            const navigator = {clipboard:{writeText(value) { writes.push(value); return Promise.resolve(); }}};
            window.setTimeout = fn => { reset = fn; };
            window.clearTimeout = () => {};
            bindResponseCopies(messages);
            click({isTrusted:false});
            """);
        Assert.True(engine.Evaluate("writes.length === 0").AsBoolean());
        foreach (var expression in new[] { "messages[0]", "{role:'error',body:'Error'}", "{role:'assistant',body:' '}", "{body:'Other'}" })
        {
            Assert.DoesNotContain("data-copy-turn", engine.Evaluate($"transcriptRow({expression},0)").AsString());
        }

        Assert.DoesNotContain("data-copy-turn", engine.Evaluate("activityCard([],2,false)").AsString());
        foreach (var mode in new[] { "false", "true" })
        {
            var html = engine.Evaluate($"transcriptRow(messages[1],1,{mode})").AsString();
            Assert.Contains("data-copy-turn=\"1\"", html);
            Assert.Contains("aria-label=\"Copy response as Markdown\"", html);
            Assert.Contains("role=\"status\"", html);
            Assert.Contains("&lt;button&gt;unsafe", html);
        }

        engine.Execute("click({isTrusted:true})");
        Assert.True(engine.Evaluate("writes.length === 1 && writes[0] === markdown").AsBoolean());
        Assert.Equal("Copied", engine.Evaluate("feedback.textContent").AsString());
        engine.Execute("reset()");
        Assert.Equal("", engine.Evaluate("feedback.textContent").AsString());
        engine.Execute("navigator.clipboard.writeText = () => Promise.reject(Error('private reason')); click({isTrusted:true})");
        Assert.Equal("Copy failed", engine.Evaluate("feedback.textContent").AsString());
        engine.Execute("reset(); delete navigator.clipboard; click({isTrusted:true})");
        Assert.Equal("Copy failed", engine.Evaluate("feedback.textContent").AsString());
    }

    [Fact]
    public void Skills_updates_preserve_offline_sources_and_compare_only_successful_catalogs()
    {
        var engine = Page();
        engine.Execute("""
            const source = { id:"one", label:"Demo", status:"ready" };
            const first = {key:"one/room-guide",name:"room-guide",sourceId:"one",sourceLabel:"Demo",
              source:"external",status:"ready",description:"Inspect",sha256:"v1"};
            const second = {...first, name:"draft", key:"one/draft"};
            const view = {skills:[first,second],sources:[source]};
            trackSkills(view);
            trackSkills({skills:[],sources:[{...source,status:"unavailable"}]});
            """);
        Assert.True(engine.Evaluate("removedSkills.length === 0").AsBoolean());
        engine.Execute("""
            trackSkills({skills:[{...first,sha256:"v2"},{...second,key:"one/new"}],sources:[source]});
            """);
        Assert.Equal("Updated", engine.Evaluate("skillChanges.get(first.key)").AsString());
        Assert.Equal("New", engine.Evaluate("skillChanges.get('one/new')").AsString());
        Assert.Equal("Draft", engine.Evaluate("removedSkills.join()").AsString());
        Assert.Equal("Room Guide", engine.Evaluate("displayName(matchingSkills(view,'room guide','ready')[0].name)").AsString());
        engine.Execute("trackSkills(view); trackSkills(view)");
        Assert.True(engine.Evaluate("skillChanges.size === 0 && removedSkills.length === 0").AsBoolean());
    }

    [Fact]
    public void Conflict_choice_is_consumed_before_post_and_rejection_requires_explicit_review()
    {
        var engine = ConflictPage();
        engine.Execute("""
            resolve.click();
            const buttons = choices;
            buttons[0].click();
            buttons[1].click();
            """);
        Assert.True(engine.Evaluate("disabledAtPost && buttons.every(b => b.disabled)").AsBoolean());
        Assert.Equal(1, engine.Evaluate("sent.length").AsNumber());
        Assert.Equal("v1", engine.Evaluate("sent[0].token").AsString());

        engine.Execute("""
            renderSkills({view:catalog("v1"),busy:true});
            renderSkills({view:{...catalog("v2"),isError:true,message:"The conflict changed."}});
            const disabledAfterRejection = choices.length === 3 && choices.every(b => b.disabled);
            choices[0].click();
            inspect.click();
            renderSkills({view:{...catalog("v2"),reloaded:true}});
            choices[1].click();
            """);
        Assert.True(engine.Evaluate("disabledAfterRejection").AsBoolean());
        Assert.Equal(1, engine.Evaluate("sent.length").AsNumber());
        Assert.True(engine.Evaluate("choices.length === 3 && choices.every(b => b.disabled)").AsBoolean());

        engine.Execute("resolve.click(); choices[0].click()");
        Assert.Equal(2, engine.Evaluate("sent.length").AsNumber());
        Assert.Equal("v2", engine.Evaluate("sent[1].token").AsString());
        Assert.Equal("custom/guide", engine.Evaluate("sent[1].text").AsString());
    }

    [Fact]
    public void Conflict_review_survives_inspection_only_for_the_same_group_version()
    {
        var engine = ConflictPage();
        Assert.True(engine.Evaluate("choices.length === 3 && choices.every(b => b.disabled)").AsBoolean());
        engine.Execute("""
            resolve.click();
            inspect.click();
            renderSkills({view:{...catalog("v1"),detail:{key:"one/guide"}}});
            """);
        Assert.True(engine.Evaluate("choices.length === 3 && choices.every(b => !b.disabled)").AsBoolean());
        engine.Execute("""
            renderSkills({view:{...catalog("v2"),detail:{key:"one/guide"}}});
            choices[1].click();
            renderSkills({view:catalog("v1")});
            choices[0].click();
            """);
        Assert.True(engine.Evaluate("choices.every(b => b.disabled) && sent.length === 0").AsBoolean());
    }

    private static Engine ConflictPage()
    {
        var engine = Page();
        engine.Execute("""
            const list = document.getElementById("skills-list");
            const pane = document.getElementById("skill-detail");
            pane.focus = () => {};
            const sent = [];
            let choices = [], disabledAtPost = false;
            post = message => {
              disabledAtPost = choices.every(b => b.disabled);
              sent.push(message);
            };
            function button(dataset, disabled = false) {
              return {dataset, disabled, addEventListener(type, listener) { this.click = listener; }};
            }
            const resolve = button({skill:"custom/guide"});
            resolve.classList = {contains: name => name === "skill-resolve"};
            const inspect = button({inspect:"one/guide"});
            list.querySelectorAll = selector => selector === "[data-skill]" ? [resolve] : [];
            pane.querySelectorAll = selector => selector === "[data-keep]" ? choices :
              selector === "[data-inspect]" ? [inspect] : [];
            Object.defineProperty(pane, "innerHTML", {set(html) {
              choices = Array.from(html.matchAll(/data-keep="([^"]+)"([^>]*)>/g),
                match => button({keep:match[1]}, match[2].includes("disabled")));
            }});
            function catalog(groupVersion) {
              const skills = ["custom","one","two"].map(id => ({
                key:id+"/guide",name:"guide",sourceId:id,sourceLabel:id,description:"Check levels",
                source:id==="custom"?"custom":"external",files:["SKILL.md"],sha256:id+"-hash",
                enabled:true,status:"conflict",groupVersion
              }));
              return {skills,sources:[]};
            }
            renderSkills({view:catalog("v1")});
            selectSkill("custom/guide");
            """);
        return engine;
    }

    private static Engine Page()
    {
        var engine = new Engine();
        engine.Execute("""
            const window = {};
            const nodes = {};
            const document = {
              addEventListener(){}, querySelectorAll(){return []},
              getElementById(id) {
                return nodes[id] ??= {value:"",addEventListener(){},querySelector(){return null},querySelectorAll(){return []}};
              }
            };
            """);
        var ui = Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui");
        engine.Execute(File.ReadAllText(Path.Combine(ui, "assistant-markdown.js")));
        engine.Execute(File.ReadAllText(Path.Combine(ui, "app.js")));
        return engine;
    }

    [Fact]
    public void Snapshot_expansion_tracks_only_open_details_in_the_same_conversation()
    {
        var script = File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "app.js"));
        var engine = new Engine();
        var start = script.IndexOf("const openActivities =", StringComparison.Ordinal);
        engine.Execute(script[start..script.IndexOf("function render(snapshot)", start, StringComparison.Ordinal)]);
        engine.Execute("""
            const timeline = {dataset:{conversation:"one", diagnostic:"true"}, querySelectorAll(selector) {
                if (selector !== "details[data-activity-key][open]") throw Error("unexpected selector");
                return ["turn-1","file-1-3"].map(activityKey => ({dataset:{activityKey}}));
            }};
            const saved = expandedActivities(timeline, "one", false);
            timeline.querySelectorAll = () => [];
            expandedActivities(timeline, "one", false);
            expandedActivities(timeline, "one", true);
            """);
        Assert.True(engine.Evaluate("saved.has('turn-1') && saved.has('file-1-3')").AsBoolean());
        Assert.False(engine.Evaluate("saved.has('file-1-1') || saved.has('turn-3')").AsBoolean());
        Assert.True(engine.Evaluate("expandedActivities(timeline, 'two').size === 0").AsBoolean());
        Assert.Contains("node.open = expanded.has(node.dataset.activityKey)", script, StringComparison.Ordinal);
    }

    private static string Render(string source)
    {
        var engine = new Engine(options => options.LimitRecursion(64).MaxStatements(100_000));
        engine.Execute(File.ReadAllText(Path.Combine(RepoRoot(), "src", "BimIt.Revit.Addin", "Assistant", "Ui", "assistant-markdown.js")));
        return engine.Invoke("renderAssistantMarkdown", source).AsString();
    }

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "BimIt.Revit.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root was not found.");
    }
}
