using System.Text.Json;
using ScreenPinNotes.Models;

namespace ScreenPinNotes.Services;

/// <summary>Immutable persistence data: later model edits cannot change an in-flight write.</summary>
public sealed record NoteSnapshot(string Id, string Metadata, string Content)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static NoteSnapshot Capture(StickyNote note)
        => new(note.Id, JsonSerializer.Serialize(note, Options), note.Content);
}

/// <summary>Which file of a note a write replaces.</summary>
public enum NoteSnapshotPart { Metadata, Content }

/// <summary>
/// Tracks successfully persisted values, including changes made directly to a model.
/// meta.json and content.md are compared and written separately: moving or recolouring a note
/// does not rewrite its body (so an edit made to content.md meanwhile survives), and when one
/// of the two writes fails, the part that did reach the disk is still known.
/// </summary>
public sealed class NoteSaveCoordinator(Action<NoteSnapshot, NoteSnapshotPart> write)
{
    // A null part has not been written (or is unknown) and is always written next time.
    private readonly Dictionary<string, (string? Metadata, string? Content)> _saved = new(StringComparer.Ordinal);

    public void Remember(NoteSnapshot snapshot) => _saved[snapshot.Id] = (snapshot.Metadata, snapshot.Content);
    public void Forget(string id) => _saved.Remove(id);
    public void ForgetPart(string id, NoteSnapshotPart part)
    {
        if (!_saved.TryGetValue(id, out var saved)) return;
        _saved[id] = part == NoteSnapshotPart.Metadata ? (null, saved.Content) : (saved.Metadata, null);
    }

    public bool Save(StickyNote note)
    {
        var snapshot = NoteSnapshot.Capture(note);
        var saved = _saved.TryGetValue(note.Id, out var previous) ? previous : (null, null);
        var writeMetadata = saved.Metadata != snapshot.Metadata;
        var writeContent = saved.Content != snapshot.Content;
        if (!writeMetadata && !writeContent)
            return false;
        // A failed write must never mark its part as saved.
        if (writeMetadata)
        {
            write(snapshot, NoteSnapshotPart.Metadata);
            _saved[note.Id] = saved = (snapshot.Metadata, saved.Content);
        }
        if (writeContent)
        {
            write(snapshot, NoteSnapshotPart.Content);
            _saved[note.Id] = (saved.Metadata, snapshot.Content);
        }
        return true;
    }

    /// <summary>Attempt every note before reporting failures to the caller.</summary>
    public static void SaveAll(IEnumerable<Action> saves)
    {
        List<Exception>? failures = null;
        foreach (var save in saves)
        {
            try { save(); }
            catch (Exception ex) { (failures ??= []).Add(ex); }
        }
        if (failures != null)
            throw new AggregateException("Some notes could not be saved.", failures);
    }
}
