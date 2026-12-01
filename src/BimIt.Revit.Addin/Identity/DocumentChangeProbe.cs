using System.Collections.Generic;
using System.Globalization;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using BimIt.Revit.Addin.GeneratedCSharpWrite;

namespace BimIt.Revit.Addin.Identity;

/// <summary>
/// Process-wide document-change counter. The Revit handler must be the startup
/// <c>DocumentChanged</c> subscription. A later subscription does not receive events.
/// The counter is global: any document change invalidates a generated-write intent.
/// A preview capture suppresses that counter until the capture ends, so the preview's
/// own commit and rollback do not invalidate the intent they are creating.
/// </summary>
internal static class DocumentChangeProbe
{
    internal const string TracedPreviewTransactionName = "BIM-IT Generated C# Preview";

    private const int StoreLimit = 5000;

    private static readonly object Gate = new();
    private static int _generation;
    private static Phase _phase = Phase.Idle;
    private static Scope? _scope;
    private static object? _watchedHost;
    private static int _otherDocumentEvents;

    public static int Generation
    {
        get
        {
            lock (Gate)
            {
                return _generation;
            }
        }
    }

    public static void Observe(DocumentChangedEventArgs args)
    {
        List<string> added;
        List<string> modified;
        List<string> deleted;
        try
        {
            added = CopyIds(args.GetAddedElementIds());
            modified = CopyIds(args.GetModifiedElementIds());
            deleted = CopyIds(args.GetDeletedElementIds());
        }
        catch
        {
            return;
        }

        var trace = TryTraceLine(args, added.Count, modified.Count, deleted.Count);
        string? operation;
        try
        {
            operation = args.Operation.ToString();
        }
        catch
        {
            operation = null;
        }

        ObserveIds(added, modified, deleted, operation, IsOtherDocument(args) ? "other" : null);
        if (trace is not null)
        {
            GeneratedCSharpWriteTrace.Write(trace);
        }
    }

    /// <summary>
    /// Classifies later events by source document. An event from any other document, or one
    /// whose document cannot be read, counts as an other-document event until the next watch.
    /// </summary>
    public static void WatchHost(object host)
    {
        lock (Gate)
        {
            _watchedHost = host;
            _otherDocumentEvents = 0;
        }
    }

    public static void EndWatch()
    {
        lock (Gate)
        {
            _watchedHost = null;
        }
    }

    public static int OtherDocumentEvents
    {
        get
        {
            lock (Gate)
            {
                return _otherDocumentEvents;
            }
        }
    }

    private static bool IsOtherDocument(DocumentChangedEventArgs args)
    {
        object? host;
        lock (Gate)
        {
            host = _watchedHost;
        }

        if (host is null)
        {
            return false;
        }

        try
        {
            return !RevitDocumentIdentity.Same(args.GetDocument(), host);
        }
        catch
        {
            return true;
        }
    }

    public static Scope BeginCapture()
    {
        var scope = new Scope();
        lock (Gate)
        {
            _phase = Phase.Capturing;
            _scope = scope;
        }

        return scope;
    }

    public static void Freeze()
    {
        lock (Gate)
        {
            if (_phase == Phase.Capturing)
            {
                _phase = Phase.Frozen;
            }
        }
    }

    public static void EndCapture()
    {
        lock (Gate)
        {
            _phase = Phase.Idle;
            _scope = null;
        }
    }

    public static void Supplement(
        Scope scope,
        IReadOnlyList<string>? added,
        IReadOnlyList<string>? modified,
        IReadOnlyList<string>? deleted)
    {
        lock (Gate)
        {
            if (!ReferenceEquals(_scope, scope) || _phase == Phase.Idle)
            {
                return;
            }

            Add(scope.Added, added);
            Add(scope.Modified, modified);
            Add(scope.Deleted, deleted);
        }
    }

    internal static void ObserveIds(
        IReadOnlyList<string>? added,
        IReadOnlyList<string>? modified,
        IReadOnlyList<string>? deleted,
        string? operation = null,
        string? otherDocument = null)
    {
        lock (Gate)
        {
            if (otherDocument is not null)
            {
                _otherDocumentEvents++;
            }

            if (_phase == Phase.Idle)
            {
                _generation++;
                return;
            }

            if (_scope is not null)
            {
                _scope.AllEvents++;
                if (_scope.Operations.Count < 20)
                {
                    _scope.Operations.Add((otherDocument is null ? "" : "other:") + (operation ?? "unknown"));
                }

                if (otherDocument is not null)
                {
                    _scope.OtherDocumentEvents++;
                    return;
                }
            }

            if (_phase != Phase.Capturing || _scope is null)
            {
                return;
            }

            _scope.Events++;
            Add(_scope.Added, added);
            Add(_scope.Modified, modified);
            Add(_scope.Deleted, deleted);
        }
    }

    internal static void ResetForTests()
    {
        lock (Gate)
        {
            _phase = Phase.Idle;
            _scope = null;
            _watchedHost = null;
            _otherDocumentEvents = 0;
        }
    }

    private static string? TryTraceLine(DocumentChangedEventArgs args, int added, int modified, int deleted)
    {
        try
        {
            var names = args.GetTransactionNames();
            if (names is null)
            {
                return null;
            }

            var match = false;
            foreach (var name in names)
            {
                if (string.Equals(name, TracedPreviewTransactionName, StringComparison.Ordinal))
                {
                    match = true;
                    break;
                }
            }

            if (!match)
            {
                return null;
            }

            return "event=" + args.Operation
                + " added=" + added.ToString(CultureInfo.InvariantCulture)
                + " modified=" + modified.ToString(CultureInfo.InvariantCulture)
                + " deleted=" + deleted.ToString(CultureInfo.InvariantCulture);
        }
        catch
        {
            return null;
        }
    }

    private static List<string> CopyIds(ICollection<ElementId>? ids)
    {
        var copy = new List<string>();
        if (ids is null)
        {
            return copy;
        }

        foreach (var id in ids)
        {
            copy.Add(id.Value.ToString(CultureInfo.InvariantCulture));
        }

        return copy;
    }

    private static void Add(IdSample sample, IReadOnlyList<string>? ids)
    {
        if (ids is null)
        {
            return;
        }

        foreach (var id in ids)
        {
            sample.Add(id);
        }
    }

    private enum Phase
    {
        Idle,
        Capturing,
        Frozen,
    }

    internal sealed class Scope
    {
        public int Events { get; set; }

        /// <summary>
        /// Every event while the scope is open, including the frozen period after the inner commit.
        /// </summary>
        public int AllEvents { get; set; }

        public List<string> Operations { get; } = [];

        public int OtherDocumentEvents { get; set; }

        public IdSample Added { get; } = new();

        public IdSample Modified { get; } = new();

        public IdSample Deleted { get; } = new();
    }

    internal sealed class IdSample
    {
        private readonly HashSet<string> _seen = new(StringComparer.Ordinal);

        public int Total { get; private set; }

        public List<string> Ids { get; } = [];

        public void Add(string id)
        {
            if (string.IsNullOrEmpty(id) || !_seen.Add(id))
            {
                return;
            }

            Total++;
            if (Ids.Count < StoreLimit)
            {
                Ids.Add(id);
            }
        }
    }
}
