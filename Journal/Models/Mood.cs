namespace Journal.Models;

public static class Mood
{
    public const string Default = "Happy";

    public static readonly IReadOnlyDictionary<string, string[]> Categories = new Dictionary<string, string[]>
    {
        ["Positive"] = ["Happy", "Excited", "Relaxed", "Grateful", "Confident"],
        ["Neutral"] = ["Calm", "Thoughtful", "Curious", "Nostalgic", "Bored"],
        ["Negative"] = ["Sad", "Angry", "Stressed", "Lonely", "Anxious"]
    };

    /// <summary>One-tap moods on Home, each with the mood it records.</summary>
    public static readonly IReadOnlyList<(string Label, string Mood)> Quick =
        [("Great", "Happy"), ("Okay", "Calm"), ("Down", "Sad")];

    public static readonly IReadOnlyList<string> All =
        Categories.SelectMany(c => c.Value).Order().ToList();

    /// <summary>CSS suffix for a mood's group: positive, neutral or negative.</summary>
    public static string Tone(string? mood) =>
        Categories.FirstOrDefault(c => c.Value.Contains(mood, StringComparer.OrdinalIgnoreCase))
            .Key?.ToLowerInvariant() ?? "neutral";

    public static string Emoji(string? mood) => mood?.ToLowerInvariant() switch
    {
        "happy" => "😊",
        "excited" => "🤩",
        "relaxed" => "😌",
        "grateful" => "🙏",
        "confident" => "😎",
        "calm" => "🙂",
        "thoughtful" => "🤔",
        "curious" => "🧐",
        "nostalgic" => "🥲",
        "bored" => "😐",
        "sad" => "😢",
        "angry" => "😠",
        "stressed" => "😣",
        "lonely" => "🥺",
        "anxious" => "😰",
        _ => "📝"
    };
}
