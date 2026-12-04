using Bruinet.Cli;
using Bruinet.Scraper.Host;

// bruinet: Bruinet's one command line (AD-028). `bruinet --help` lists the commands.
// Run from a copy of its build (`bruinet run-copy`), it holds that copy for as long as it runs, so no other start removes it.
using var held = Bruinet.Core.Composition.ProgramCopy.Hold();

// In an app's own Scraper project, `bruinet scrape …` is that project's to run, with the app's records and readers.
if (args is ["scrape", .. var scrape] && ScraperAppProject.Find(Environment.CurrentDirectory) is { } app)
    return await ScraperAppProject.RunAsync(app, scrape);

// What is written is UTF-8, also into a file or a pipe: a middle dot or an arrow is itself on any code page.
try
{
    Console.OutputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
}
catch (IOException)
{
    // No console to set it on; the output is written as the host reads it.
}

return await BruinetCommand.RunAsync(args, CliIo.Console());
