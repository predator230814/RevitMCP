using BimIt.Revit.Assistant.Ipc;

namespace BimIt.Revit.Addin.Assistant;

internal sealed record ActivityNote(int Sequence, string Key, string Kind, string Label, string State, SkillReadTrace? SkillRead);

internal sealed record AssistantTranscriptEntry(string Role, string Title, string Body, string? Used = null, ActivityNote[]? Activities = null);

internal sealed class AssistantConversation
{
    private readonly List<AssistantTranscriptEntry> _entries = [];

    public AssistantConversation()
    {
        ConversationId = NewId();
    }

    public string ConversationId { get; private set; }

    public IReadOnlyList<AssistantTranscriptEntry> Entries => _entries;

    public void Add(string role, string title, string body, string? used = null, ActivityNote[]? activities = null)
    {
        _entries.Add(new AssistantTranscriptEntry(role, title, body, used, activities));
    }

    public void Reset()
    {
        _entries.Clear();
        ConversationId = NewId();
    }

    private static string NewId() => Guid.NewGuid().ToString("N");
}
