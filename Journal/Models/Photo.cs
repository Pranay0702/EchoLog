using SQLite;

namespace Journal.Models;

/// <summary>A photo belongs to a day. There is one entry per day, so the date links the two.</summary>
public sealed class Photo
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public DateTime EntryDate { get; set; }

    /// <summary>JPEG, already scaled down by the page.</summary>
    public byte[] Data { get; set; } = [];

    /// <summary>Whether <see cref="Data"/> is encrypted. Only true in the database.</summary>
    public bool IsSealed { get; set; }

    [Ignore]
    public string Url => $"data:image/jpeg;base64,{Convert.ToBase64String(Data)}";
}
