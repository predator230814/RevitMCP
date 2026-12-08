using BimIt.Revit.Addin.LinkedModel;
using BimIt.Revit.Contracts;
using Xunit;

namespace BimIt.Revit.Addin.Tests;

public sealed class LinkedModelIdentityTests
{
    private const string Host = "host-doc-a";
    private const string Instance1 = "inst-1-0001";
    private const string Instance2 = "inst-2-0002";
    private const string Wall = "wall-unique-id-0001";

    [Fact]
    public void Two_instances_of_one_link_get_distinct_handles_for_identical_element_unique_ids()
    {
        var probe = new FakeProbe(Host);
        probe.Links[Instance1] = Loaded("fp-A");
        probe.Links[Instance2] = Loaded("fp-A");
        var resolver = Resolver(probe);

        var first = resolver.Issue(Instance1, Wall);
        var second = resolver.Issue(Instance2, Wall);

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.NotEqual(first, second);
        Assert.EndsWith("." + Wall, first, StringComparison.Ordinal);
        Assert.EndsWith("." + Wall, second, StringComparison.Ordinal);
    }

    [Fact]
    public void Issuing_is_deterministic_and_a_reference_resolves_to_its_own_instance_only()
    {
        var probe = new FakeProbe(Host);
        probe.Links[Instance1] = Loaded("fp-A");
        probe.Links[Instance2] = Loaded("fp-A");
        probe.Elements[(Instance1, Wall)] = LinkedElementKind.Element;
        probe.Elements[(Instance2, Wall)] = LinkedElementKind.Element;
        var resolver = Resolver(probe);

        var one = resolver.Issue(Instance1, Wall)!;
        Assert.Equal(one, resolver.Issue(Instance1, Wall));
        var two = resolver.Issue(Instance2, Wall)!;

        var resolvedOne = resolver.Resolve(one);
        var resolvedTwo = resolver.Resolve(two);
        Assert.True(resolvedOne.IsResolved);
        Assert.Equal(Instance1, resolvedOne.LinkInstanceUniqueId);
        Assert.Equal(Wall, resolvedOne.LinkedElementUniqueId);
        Assert.Equal(Instance2, resolvedTwo.LinkInstanceUniqueId);
    }

    [Fact]
    public void A_reference_resolves_in_a_new_resolver_over_the_same_process_registry()
    {
        var registry = new LinkedHandleRegistry();
        var probe = new FakeProbe(Host);
        probe.Links[Instance1] = Loaded("fp-A");
        probe.Elements[(Instance1, Wall)] = LinkedElementKind.Element;

        var reference = new LinkedElementResolver(registry, probe).Issue(Instance1, Wall)!;

        Assert.True(new LinkedElementResolver(registry, probe).Resolve(reference).IsResolved);
    }

    [Fact]
    public void A_replaced_or_resaved_link_source_is_refused_and_never_resolved_against_the_new_content()
    {
        var probe = new FakeProbe(Host);
        probe.Links[Instance1] = Loaded("fp-A");
        probe.Elements[(Instance1, Wall)] = LinkedElementKind.Element;
        var resolver = Resolver(probe);
        var reference = resolver.Issue(Instance1, Wall)!;

        probe.Links[Instance1] = Loaded("fp-B");

        Assert.Equal(LinkedResolveOutcome.LinkSourceChanged, resolver.Resolve(reference).Outcome);

        // The new source gets a different handle, so the old reference never aliases the new content.
        var reissued = resolver.Issue(Instance1, Wall)!;
        Assert.NotEqual(reference, reissued);
        Assert.True(resolver.Resolve(reissued).IsResolved);
        Assert.Equal(LinkedResolveOutcome.LinkSourceChanged, resolver.Resolve(reference).Outcome);

        // Reverting to the original content makes the original reference valid again, exactly.
        probe.Links[Instance1] = Loaded("fp-A");
        Assert.True(resolver.Resolve(reference).IsResolved);
    }

    [Fact]
    public void An_unloaded_or_removed_link_is_reported_precisely()
    {
        var probe = new FakeProbe(Host);
        probe.Links[Instance1] = Loaded("fp-A");
        probe.Elements[(Instance1, Wall)] = LinkedElementKind.Element;
        var resolver = Resolver(probe);
        var reference = resolver.Issue(Instance1, Wall)!;

        probe.Links[Instance1] = new LinkedLinkFacts(LinkedLinkStatus.NotLoaded, "");
        Assert.Equal(LinkedResolveOutcome.LinkNotLoaded, resolver.Resolve(reference).Outcome);

        probe.Links.Remove(Instance1);
        Assert.Equal(LinkedResolveOutcome.LinkNotFound, resolver.Resolve(reference).Outcome);
    }

    [Fact]
    public void A_reference_issued_for_another_host_document_is_link_not_found_and_leaks_nothing()
    {
        var registry = new LinkedHandleRegistry();
        var probeA = new FakeProbe("host-doc-a");
        probeA.Links[Instance1] = Loaded("fp-A");
        probeA.Elements[(Instance1, Wall)] = LinkedElementKind.Element;
        var probeB = new FakeProbe("host-doc-b");
        probeB.Links[Instance1] = Loaded("fp-A");
        probeB.Elements[(Instance1, Wall)] = LinkedElementKind.Element;

        var reference = new LinkedElementResolver(registry, probeA).Issue(Instance1, Wall)!;
        var resolution = new LinkedElementResolver(registry, probeB).Resolve(reference);

        Assert.Equal(LinkedResolveOutcome.LinkNotFound, resolution.Outcome);
        Assert.Equal(0, probeB.GetLinkCalls);
    }

    [Theory]
    [InlineData("NotFound", "ElementNotFound")]
    [InlineData("ElementType", "ElementType")]
    [InlineData("NestedLink", "NestedLink")]
    [InlineData("ReferenceUnavailable", "ReferenceUnavailable")]
    public void Element_problems_map_to_distinct_outcomes_without_a_link_substitute(string kindName, string expectedName)
    {
        var kind = Enum.Parse<LinkedElementKind>(kindName);
        var expected = Enum.Parse<LinkedResolveOutcome>(expectedName);
        var probe = new FakeProbe(Host);
        probe.Links[Instance1] = Loaded("fp-A");
        probe.Elements[(Instance1, Wall)] = LinkedElementKind.Element;
        var resolver = Resolver(probe);
        var reference = resolver.Issue(Instance1, Wall)!;

        probe.Elements[(Instance1, Wall)] = kind;
        var resolution = resolver.Resolve(reference);

        Assert.Equal(expected, resolution.Outcome);
        Assert.Equal("", resolution.LinkInstanceUniqueId);
        Assert.Equal("", resolution.LinkedElementUniqueId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("wall-unique-id-0001")]
    [InlineData("le1.0123456789ab.")]
    [InlineData("le1.0123456789ab.wall-unique-id-0001")]
    [InlineData("sr1.l.0123456789ab.wall-unique-id-0001")]
    public void A_bare_unique_id_or_an_unknown_handle_never_resolves(string? value)
    {
        var probe = new FakeProbe(Host);
        probe.Links[Instance1] = Loaded("fp-A");
        probe.Elements[(Instance1, Wall)] = LinkedElementKind.Element;
        var resolver = Resolver(probe);

        var outcome = resolver.Resolve(value).Outcome;

        Assert.True(outcome is LinkedResolveOutcome.Malformed or LinkedResolveOutcome.LinkNotFound);
        Assert.Equal(0, probe.ClassifyCalls);
    }

    [Fact]
    public void Issue_returns_null_for_an_unloaded_link_an_unknown_link_or_an_unsafe_id()
    {
        var probe = new FakeProbe(Host);
        probe.Links[Instance1] = new LinkedLinkFacts(LinkedLinkStatus.NotLoaded, "");
        probe.Links[Instance2] = new LinkedLinkFacts(LinkedLinkStatus.Loaded, "");
        var resolver = Resolver(probe);

        Assert.Null(resolver.Issue(Instance1, Wall));
        Assert.Null(resolver.Issue("unknown-instance", Wall));
        Assert.Null(resolver.Issue(Instance2, Wall));
        Assert.Null(resolver.Issue(Instance1, "bad id"));
        Assert.Null(resolver.Issue("", Wall));
        Assert.Null(resolver.Issue(Instance1, ""));
    }

    [Fact]
    public void The_registry_never_reuses_a_handle_for_a_different_link_key()
    {
        var sequence = new Queue<string>(["aaaaaaaaaaaa", "aaaaaaaaaaaa", "bbbbbbbbbbbb", "NOT-HEX-0000", "cccccccccccc"]);
        var registry = new LinkedHandleRegistry(sequence.Dequeue);

        var a = registry.GetOrIssue(new LinkedLinkKey("h", "i1", "f"));
        var b = registry.GetOrIssue(new LinkedLinkKey("h", "i2", "f"));
        var c = registry.GetOrIssue(new LinkedLinkKey("h", "i3", "f"));

        Assert.Equal(new[] { "aaaaaaaaaaaa", "bbbbbbbbbbbb", "cccccccccccc" }, new[] { a, b, c });
        Assert.Equal(a, registry.GetOrIssue(new LinkedLinkKey("h", "i1", "f")));
        Assert.True(registry.TryGet(b, out var key));
        Assert.Equal(new LinkedLinkKey("h", "i2", "f"), key);
        Assert.False(registry.TryGet("dddddddddddd", out _));
    }

    private static LinkedElementResolver Resolver(FakeProbe probe) => new(new LinkedHandleRegistry(), probe);

    private static LinkedLinkFacts Loaded(string fingerprint) => new(LinkedLinkStatus.Loaded, fingerprint);

    private sealed class FakeProbe(string hostDocumentId) : ILinkedModelProbe
    {
        public Dictionary<string, LinkedLinkFacts> Links { get; } = new(StringComparer.Ordinal);

        public Dictionary<(string Instance, string Element), LinkedElementKind> Elements { get; } = [];

        public int GetLinkCalls { get; private set; }

        public int ClassifyCalls { get; private set; }

        public string HostDocumentId { get; } = hostDocumentId;

        public LinkedLinkFacts GetLink(string linkInstanceUniqueId)
        {
            GetLinkCalls++;
            return Links.TryGetValue(linkInstanceUniqueId, out var facts) ? facts : LinkedLinkFacts.Missing;
        }

        public LinkedElementKind Classify(string linkInstanceUniqueId, string linkedElementUniqueId)
        {
            ClassifyCalls++;
            return Elements.TryGetValue((linkInstanceUniqueId, linkedElementUniqueId), out var kind) ? kind : LinkedElementKind.NotFound;
        }
    }
}
