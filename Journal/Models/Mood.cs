namespace Journal.Models;

public static class Mood
{
    public static readonly Dictionary<string, string[]> Categories = new()
    {
        ["Positive"] = new[] { "Happy", "Excited", "Relaxed", "Grateful", "Confident" },
        ["Neutral"] = new[] { "Calm", "Thoughtful", "Curious", "Nostalgic", "Bored" },
        ["Negative"] = new[] { "Sad", "Angry", "Stressed", "Lonely", "Anxious" }
    };
}
