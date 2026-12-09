using System.Text;
using Spectre.Console;
using Spectre.Console.Cli;
using Spectre.Console.Cli.Help;
using Spectre.Console.Rendering;

namespace Tagium.Cli;

/// <summary>
/// Spectre.Console.Cli 0.57.2 renders a branch row in the COMMANDS grid from the branch's
/// Description, but nothing in the public configuration API ever sets it (IBranchConfigurator
/// only exposes WithAlias), so 'tag', 'alias' and 'root' show as bare lines. This help provider
/// subclasses the built-in one, re-renders the COMMANDS section with fallback descriptions for
/// branches, and emits the same fallback as a DESCRIPTION block on branch pages; everything else
/// (usage, options, arguments, examples, footer) is the stock Spectre output.
/// </summary>
public sealed class TagiumHelpProvider : HelpProvider
{
    private static readonly IReadOnlyDictionary<string, string> BranchDescriptions =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["tag"] = "Manage tags: list, create, edit, rename, delete, assign, unassign, and alias.",
            ["alias"] = "Manage tag aliases (aliases match in search and tag: queries).",
            ["root"] = "Manage library roots: list, add, remove, enable, disable.",
        };

    /// <summary>
    /// Top-level spellings that still work but are documented only under their new home
    /// (for example, <c>alias</c> is now <c>tag alias</c>).
    /// </summary>
    private static readonly IReadOnlySet<string> LegacyRootCommands =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "alias" };

    public TagiumHelpProvider(ICommandAppSettings settings)
        : base(settings)
    {
    }

    public override IEnumerable<IRenderable> GetDescription(ICommandModel model, ICommandInfo? command)
    {
        if (command is { IsBranch: true, Description: null }
            && BranchDescriptions.TryGetValue(command.Name, out string? fallback))
        {
            string description = TrimTrailingPeriod ? fallback.TrimEnd('.') : fallback;
            return [
                new Text($"DESCRIPTION:\n{description}\n\n")
            ];
        }

        return base.GetDescription(model, command);
    }

    public override IEnumerable<IRenderable> GetCommands(ICommandModel model, ICommandInfo? command)
    {
        ICommandContainer commandContainer = command ?? (ICommandContainer)model;
        bool isDefaultCommand = command?.IsDefaultCommand ?? false;

        List<ICommandInfo> commands =
            (isDefaultCommand ? model.Commands : commandContainer.Commands)
                .Where(child => !child.IsHidden)
                .Where(child => command is not null || !LegacyRootCommands.Contains(child.Name))
                .ToList();
        if (commands.Count == 0)
        {
            return Array.Empty<IRenderable>();
        }

        var result = new List<IRenderable> { new Text("\nCOMMANDS:\n") };

        var grid = new Grid();
        grid.AddColumn(new GridColumn { Padding = new Padding(4, 4), NoWrap = true });
        grid.AddColumn(new GridColumn { Padding = new Padding(0, 0) });

        foreach (ICommandInfo child in commands)
        {
            var line = new StringBuilder(child.Name);
            string requiredArgs = string.Concat(child.Parameters
                .OfType<ICommandArgument>()
                .Where(argument => argument.IsRequired)
                .OrderBy(argument => argument.Position)
                .Select(argument => $" <{argument.Value}>"));
            _ = line.Append(requiredArgs);

            string? description = child.Description;
            if (description is null && BranchDescriptions.TryGetValue(child.Name, out string? fallback))
            {
                description = fallback;
            }

            if (description is not null && TrimTrailingPeriod)
            {
                description = description.TrimEnd('.');
            }

            grid.AddRow(new Text(line.ToString().TrimEnd()), new Text(description ?? " "));
        }

        result.Add(grid);
        return result;
    }
}
