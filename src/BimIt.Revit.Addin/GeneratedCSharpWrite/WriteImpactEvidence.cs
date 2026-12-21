using System.Collections.Immutable;

namespace BimIt.Revit.Addin.GeneratedCSharpWrite;

internal enum ImpactField
{
    Comments, Mark, TypeMark, Type, Name, Pinned, Position, Rotation,
    Scale, Template, Detail, CropActive, CropVisible, DisplayStyle,
    TagText, TagHead, TagDepth, Leader, Orphaned, Orientation,
}

internal enum EvidenceState { Unknown, CheckedFieldsMatch, Measured }

internal abstract record ImpactValue
{
    internal sealed record Text(string? Value) : ImpactValue;
    internal sealed record Number(long Value) : ImpactValue;
    internal sealed record Reference(long Id, string? Label) : ImpactValue;
    internal sealed record Flag(bool Value) : ImpactValue;
    internal sealed record Angle(double Radians) : ImpactValue;
    internal sealed record Point(double X, double Y, double Z) : ImpactValue
    {
        public double Dot(Point other) => X * other.X + Y * other.Y + Z * other.Z;

        public bool Near(Point other) =>
            Math.Abs(X - other.X) <= Tolerance && Math.Abs(Y - other.Y) <= Tolerance && Math.Abs(Z - other.Z) <= Tolerance;

        public bool Finite => double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Z);
    }

    // Projection relative to the fixed model origin. A plan's View.Origin need not be defined.
    internal sealed record Head(long Owner, Point Position, Point Right, Point Up, Point Normal) : ImpactValue
    {
        public bool Valid => Owner >= 0 && Position.Finite &&
            Math.Abs(Right.Dot(Right) - 1) < Tolerance && Math.Abs(Up.Dot(Up) - 1) < Tolerance &&
            Math.Abs(Normal.Dot(Normal) - 1) < Tolerance && Math.Abs(Right.Dot(Up)) < Tolerance &&
            Math.Abs(Right.Dot(Normal)) < Tolerance && Math.Abs(Up.Dot(Normal)) < Tolerance;

        public bool SameFrame(Head other) => Valid && other.Valid && Owner == other.Owner &&
            Right == other.Right && Up == other.Up && Normal == other.Normal;

        public Point Project() => new(Position.Dot(Right), Position.Dot(Up), Position.Dot(Normal));
    }

    public const double Tolerance = 1e-8; // internal feet or radians
}

internal sealed record ImpactSnapshot(string Identity, string Kind,
    ImmutableDictionary<ImpactField, ImpactValue> Fields, bool Incomplete);

internal sealed record FieldDifference(ImpactField Field, ImpactValue Before, ImpactValue After)
{
    public bool Technical => Field == ImpactField.TagDepth;
}

internal sealed record ElementEvidence(EvidenceState State, bool Incomplete, ImmutableArray<FieldDifference> Differences)
{
    public static readonly ElementEvidence Unknown = new(EvidenceState.Unknown, true, []);

    public static ElementEvidence Compare(ImpactSnapshot before, ImpactSnapshot after)
    {
        if (string.IsNullOrEmpty(before.Identity) || before.Identity != after.Identity || before.Kind != after.Kind)
        {
            return Unknown;
        }

        var differences = ImmutableArray.CreateBuilder<FieldDifference>();
        var incomplete = before.Incomplete || after.Incomplete || before.Fields.Count != after.Fields.Count;
        var compared = 0;
        foreach (var (key, oldValue) in before.Fields.OrderBy(pair => pair.Key))
        {
            if (!after.Fields.TryGetValue(key, out var newValue) || oldValue.GetType() != newValue.GetType())
            {
                incomplete = true;
                continue;
            }

            if (oldValue is ImpactValue.Head a && newValue is ImpactValue.Head b)
            {
                if (!a.SameFrame(b))
                {
                    incomplete = true;
                    continue;
                }

                var left = a.Project();
                var right = b.Project();
                if (Math.Abs(left.X - right.X) > ImpactValue.Tolerance || Math.Abs(left.Y - right.Y) > ImpactValue.Tolerance)
                {
                    differences.Add(new(ImpactField.TagHead, left, right));
                }

                if (Math.Abs(left.Z - right.Z) > ImpactValue.Tolerance)
                {
                    differences.Add(new(ImpactField.TagDepth, left, right));
                }
            }
            else if (!Equivalent(oldValue, newValue))
            {
                differences.Add(new(key, oldValue, newValue));
            }

            compared++;
        }

        if (differences.Count > 0)
        {
            return new(EvidenceState.Measured, incomplete, differences.ToImmutable());
        }

        return incomplete || compared == 0 ? Unknown : new(EvidenceState.CheckedFieldsMatch, false, []);
    }

    private static bool Equivalent(ImpactValue a, ImpactValue b) => (a, b) switch
    {
        (ImpactValue.Reference x, ImpactValue.Reference y) => x.Id == y.Id,
        (ImpactValue.Point p, ImpactValue.Point q) => p.Near(q),
        (ImpactValue.Angle x, ImpactValue.Angle y) => Math.Abs(x.Radians - y.Radians) <= ImpactValue.Tolerance,
        _ => a == b,
    };
}

// Per-side limits apply only to optional enrichment. The raw probe and rollback checks use all their original IDs.
internal sealed class ImpactBudget(TimeProvider clock)
{
    public const int MaxElements = 32;
    public const int MaxFields = 16;
    public const int MaxTextLength = 160;
    private int _remainingChars = 32 * 1024;
    private readonly long _start = clock.GetTimestamp();

    public bool Expired => clock.GetElapsedTime(_start).TotalMilliseconds >= 25;

    public bool Accept(string text)
    {
        if (text.Length > MaxTextLength || text.Length > _remainingChars)
        {
            return false;
        }

        _remainingChars -= text.Length;
        return true;
    }
}

internal sealed class WriteImpactEvidence(TimeProvider? clock = null, Func<Exception, bool>? canRecover = null)
{
    private readonly List<(string Id, ImpactSnapshot? After)> _committed = [];

    public void Capture(IReadOnlyList<string> modified, Func<string, ImpactBudget, ImpactSnapshot?> read)
    {
        var budget = new ImpactBudget(clock ?? TimeProvider.System);
        for (var i = 0; i < Math.Min(modified.Count, ImpactBudget.MaxElements) && !budget.Expired; i++)
        {
            var id = modified[i];
            ImpactSnapshot? after = null;
            try
            {
                after = read(id, budget);
            }
            catch (Exception error) when (canRecover?.Invoke(error) ?? true)
            {
                // Preserve the slot. Later evidence must never shift to a different raw observation.
            }

            _committed.Add((id, after));
        }
    }

    public ImmutableArray<ElementEvidence> CompareRestored(Func<string, ImpactBudget, ImpactSnapshot?> read)
    {
        var budget = new ImpactBudget(clock ?? TimeProvider.System);
        var results = ImmutableArray.CreateBuilder<ElementEvidence>();
        foreach (var (id, after) in _committed)
        {
            if (budget.Expired)
            {
                break;
            }

            var result = ElementEvidence.Unknown;
            try
            {
                if (after != null && read(id, budget) is { } before)
                {
                    result = ElementEvidence.Compare(before, after);
                }
            }
            catch (Exception error) when (canRecover?.Invoke(error) ?? true)
            {
                // A failed read or comparison cannot erase a raw modification.
            }

            results.Add(result);
        }

        return results.ToImmutable();
    }
}
