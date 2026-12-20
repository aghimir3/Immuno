using System.Net;
using System.Text;

namespace Immuno;

internal static class Guide
{
    public static string Build(Scan scan)
    {
        static string E(string text) => WebUtility.HtmlEncode(text);
        var rows = new StringBuilder();
        foreach (var c in scan.Candidates)
            rows.Append($"<tr><td><b>{E(c.Method)}</b><br>{E(c.Type)}</td><td>{(c.JsonArray ? "1 array" : c.Inputs.ToString())}</td><td>{E(c.Project)}<br>{E(c.File)} · line {c.Line}</td></tr>");
        if (rows.Length == 0) rows.Append("<tr><td colspan=3>No direct C# matches. Use the external host below.</td></tr>");
        var languages = string.Join(" &nbsp; · &nbsp; ", scan.Languages.Select(p => $"{E(p.Key)} {p.Value}"));
        if (languages.Length == 0) languages = "No recognized source files. The local bridge is still available.";
        string notes = string.Join("", scan.Notes.Select(x => $"<li>{E(x)}</li>"));
        var sample = scan.Candidates.OrderBy(c => c.Inputs).FirstOrDefault();
        var example = "";
        if (sample != null)
        {
            string extra = sample.Inputs == 1 ? "" : "immuno.Store.Save(99, \"Second text\");\nimmuno.Store.Grant(\"Mira\", 99);\n";
            string ids = sample.Inputs == 1 ? "42" : "42, 99";
            string type = "global::" + string.Join(".", sample.Type.Split('.').Select(x =>
                Microsoft.CodeAnalysis.CSharp.SyntaxFacts.GetKeywordKind(x) == Microsoft.CodeAnalysis.CSharp.SyntaxKind.None ? x : "@" + x));
            string text = sample.JsonArray ? "[\\\"Ari Park\\\", null, \\\"Terrace\\\"]" : "Example text";
            string content = $"var immuno = new Observed.Actions.{Adapters.Name(scan, sample.Type)}(typeof({type}));\n" +
                $"immuno.Store.Save(42, \"{text}\");\nimmuno.Store.Grant(\"Mira\", 42);\n" + extra +
                $"var job = immuno.Select{Adapters.Identifier(sample.Method)}(\"Mira\", {ids});\nstring? released = job.Run();";
            example = "<p>Reference the generated project and your feature library from the trusted application. " +
                "Here is a generated call for the first matching signature. Replace the sample store operations with trusted data and authorization decisions.</p><pre>" +
                E(content) + "</pre><p>Read <a href=\"Actions.g.cs\">Actions.g.cs</a> for every generated method.</p>";
        }
        return $$"""
        <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
        <meta http-equiv="Content-Security-Policy" content="default-src 'none';style-src 'unsafe-inline';base-uri 'none'">
        <title>Immuno | Repository Report</title>
        <style>
        *{box-sizing:border-box}body{background:#f5f8f6;color:#142f36;font:17px/1.6 'Segoe UI',sans-serif;margin:auto;width:min(94%,960px);padding:48px 8px}
        h1,h2{font:normal clamp(36px,6vw,62px)/1.08 Georgia;letter-spacing:-.03em;margin:18px 0}h2{font-size:32px;margin-top:40px}
        .flag,b,a,summary{color:#05654f}a{text-underline-offset:4px}.flag{letter-spacing:.1em;font:600 13px Consolas,monospace}
        .grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(160px,1fr));gap:12px;margin:26px 0}
        .grid div,table,details{background:white;border:1px solid #d1dfd9;border-radius:12px}.grid div,details{padding:16px}.grid b{display:block;font:normal 36px Georgia}
        table{width:100%;text-align:left;border-spacing:0;font-size:15px;table-layout:fixed}th,td{padding:12px;overflow-wrap:anywhere}td{border-top:1px solid #d1dfd9}th:nth-child(2){width:80px}
        pre{padding:16px;background:#12333a;color:#eefffa;overflow:auto;border-radius:9px;user-select:all;cursor:copy;font:15px/1.6 Consolas,monospace}
        .note{padding:15px 20px;background:#fff1cf;border-left:3px solid #cf8721}summary{cursor:pointer;font-weight:600}
        p,li{overflow-wrap:anywhere;max-width:84ch}code{font-size:.92em}details{margin:12px 0}small{color:#4d6063}
        </style></head><body><div class="flag">Immuno &nbsp; / &nbsp; Generated Host</div><h1>What the Generator Found</h1>
        <p>{{languages}}</p><div class="grid"><div><b>{{scan.Projects.Length}}</b>C# Projects</div><div><b>{{scan.Candidates.Length}}</b>Candidate Methods</div><div><b>{{scan.Unsupported}}</b>Other Signatures</div><div><b>{{scan.SkippedLinks}}</b>Links Skipped</div></div>
        <p class="note"><b>Awaiting integration.</b> No repository code ran during generation. The original application is unchanged. Only actions routed through this host receive its checks.</p>
        <h2>Check the Generated Host</h2><p>Run in this directory. Click a command to select it, then press Ctrl+C or Command+C.</p>
        <pre>dotnet run -- --self-test</pre><pre>dotnet run -- --list</pre>
        <h2>Choose a Trusted C# Class</h2><table><tr><th>Action and Class</th><th>Inputs</th><th>Project and Source</th></tr>{{rows}}</table>
        <p>The scan considers public static methods on public top-level classes with one or two string parameters and a string result. An array of strings in and an array of strings out also work. Each array is a single JSON document. Adapt its contents and length to the real method. Only grant access if the entire record may be processed together.</p>
        <p>The generator reads C# syntax and associates files with their nearest project. It cannot confirm build membership, purity, permissions or intent.</p>
        <p>The host supplies identity, grants and confirmed IDs. Only approve classes whose discovered methods are all suitable for this use.</p>
        {{example}}
        <p>Or run a private child process with a trusted compiled library. Use <code>begin</code> to run the selected method and then <code>publish</code> to release it. The input and result stay inside this process until release.</p>
        <pre>dotnet run -- --stdio --bind "PATH/Library.dll" Namespace.Class</pre>
        <h2>Use It From Another Language</h2>
        <p>Start the child process once. Send one JSON object per line over private standard input and read one reply per line. Replace Preview and 1 with the action name and number of inputs. A second action can be added by repeating the option.</p>
        <pre>dotnet run -- --stdio --external Preview 1</pre>
        <p>Try the lines in <a href="example.jsonl">example.jsonl</a> with a fresh process. Mira’s swapped delivery stops before any work. Leo’s independent job releases the supplied sample result. Use the returned job and attempt numbers in real calls.</p>
        <details open><summary>Protocol and Trust Boundary</summary><p><b>save, grant, revoke</b> maintain the trusted session’s text records and grants. <b>select</b> fixes user, action and ordered input IDs. <b>begin</b> compares the delivery and checks the original revisions and grants.</p>
        <p>In external mode the host receives a <b>work</b> reply with the selected inputs, invokes its existing function and sends <b>submit</b> with the result. For a bound C# class the broker stages the result itself. Both require <b>publish</b>. A trusted supervisor can request <b>retry</b> once or <b>cancel</b>.</p>
        <p>Only the parent owns these commands. Never forward a client request as a command. Job IDs are local handles, not credentials. The parent and workers must be trusted. Code with independent access or side effects can bypass these checks. Use one process per trust boundary. Data and grants live in memory until exit.</p></details>
        <details><summary>What Was Skipped</summary><p>Hidden entries, linked paths, common build outputs, dependencies and large or unsupported C# files may be skipped. Inventory and C# source fingerprints are in <a href="inventory.json">inventory.json</a>. A scan is not a security audit.</p><ul>{{notes}}</ul></details>
        <p><small>Generated offline · no model, service or key required</small></p></body></html>
        """.ReplaceLineEndings("\n") + "\n";
    }
}
