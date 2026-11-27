// C# scripts (.csx) against a suite's page objects: Run script and Check script above each one, through the same
// `bruinet script run | check` an agent's run_script and check_script answer for. The answer goes to an output pane.
import * as childProcess from "child_process";
import * as path from "path";
import * as vscode from "vscode";

// The editor's stub (bruinet script init), which has nothing to run.
const stubFile = "_globals.csx";

/** The lenses and commands for scripts: registered once, with the server's dll. */
export function registerScripts(context: vscode.ExtensionContext, server: string): void {
  const output = vscode.window.createOutputChannel("Bruinet Scripts");
  const lenses = new ScriptLenses();
  context.subscriptions.push(
    output,
    vscode.languages.registerCodeLensProvider({ scheme: "file", pattern: "**/*.csx" }, lenses),
    vscode.commands.registerCommand("bruinetBdd.runScript", (uri?: vscode.Uri) => run(server, output, "run", uri)),
    vscode.commands.registerCommand("bruinetBdd.checkScript", (uri?: vscode.Uri) => run(server, output, "check", uri)),
  );
}

// At the top of each script, not of the editor's stub, which has nothing to run.
class ScriptLenses implements vscode.CodeLensProvider {
  provideCodeLenses(document: vscode.TextDocument): vscode.CodeLens[] {
    if (path.basename(document.uri.fsPath).toLowerCase() === stubFile) {
      return [];
    }

    const top = new vscode.Range(0, 0, 0, 0);
    return [
      new vscode.CodeLens(top, { title: "$(play) Run script", command: "bruinetBdd.runScript", arguments: [document.uri] }),
      new vscode.CodeLens(top, { title: "$(check) Check script", command: "bruinetBdd.checkScript", arguments: [document.uri] }),
    ];
  }
}

async function run(server: string, output: vscode.OutputChannel, verb: "run" | "check", uri?: vscode.Uri): Promise<void> {
  const file = uri ?? vscode.window.activeTextEditor?.document.uri;
  if (!file || !file.fsPath.toLowerCase().endsWith(".csx")) {
    void vscode.window.showWarningMessage("Open a .csx script to run or check it.");
    return;
  }

  // What runs is what is on disk.
  await vscode.workspace.textDocuments.find((document) => document.uri.fsPath === file.fsPath)?.save();
  const solution = vscode.workspace.getWorkspaceFolder(file)?.uri.fsPath ?? path.dirname(file.fsPath);
  output.show(true);
  output.appendLine(`> bruinet script ${verb} ${vscode.workspace.asRelativePath(file)}`);
  await vscode.window.withProgress(
    { location: vscode.ProgressLocation.Window, title: verb === "run" ? "Running the script on the suite's runner" : "Checking the script" },
    () =>
      new Promise<void>((resolve) => {
        const child = childProcess.spawn("dotnet", [server, "script", verb, file.fsPath, "--solution", solution], { cwd: solution });
        child.stdout.on("data", (data: Buffer) => output.append(data.toString()));
        child.stderr.on("data", (data: Buffer) => output.append(data.toString()));
        child.on("error", (error) => {
          output.appendLine(error.message);
          resolve();
        });
        child.on("close", (code) => {
          output.appendLine(code === 0 ? "" : `(exit ${code}: ${exitMeaning(code)})`);
          resolve();
        });
      }),
  );
}

// The command line's exit codes (D3).
function exitMeaning(code: number | null): string {
  switch (code) {
    case 1:
      return "the script failed or timed out";
    case 2:
      return "it does not compile, or could not run";
    case 130:
      return "stopped";
    default:
      return "ended";
  }
}
