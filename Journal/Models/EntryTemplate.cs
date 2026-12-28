namespace Journal.Models;

public sealed record EntryTemplate(string Name, string Content)
{
    public static readonly IReadOnlyList<EntryTemplate> All =
    [
        new("Gratitude", "## Three things I'm grateful for\n\n1. \n2. \n3. \n\n## Why they mattered\n\n"),
        new("Daily review", "## What went well\n\n- \n\n## What was hard\n\n- \n\n## Tomorrow I will\n\n- "),
        new("Study log", "## What I studied\n\n- \n\n## What I understood\n\n\n\n## Still unclear\n\n- \n\n## Next step\n\n")
    ];
}
