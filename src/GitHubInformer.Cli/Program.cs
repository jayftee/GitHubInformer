using System.Text;
using GitHubInformer.Cli;

Console.OutputEncoding = Encoding.UTF8;

// The content root is the app folder, so a scheduled task finds its settings whatever its start-in folder.
return await CliApplication.RunAsync(args, AppContext.BaseDirectory, Console.Out, Console.Error).ConfigureAwait(false);
