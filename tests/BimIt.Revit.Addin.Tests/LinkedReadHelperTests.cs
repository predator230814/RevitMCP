using BimIt.Revit.Addin.CSharpQuery;
using BimIt.Revit.Addin.LinkedModel;
using BimIt.Revit.Compiler;
using BimIt.Revit.Contracts;
using Xunit;

namespace BimIt.Revit.Addin.Tests;

/// <summary>
/// ADR-0032: the ownership rule behind <c>elementRef</c> (host only) and <c>linkedElementRef</c> (policy 6), and the
/// per-connection read policy choice.
/// </summary>
public sealed class LinkedReadHelperTests
{
    private const string Host = "host-doc-a";
    private const string Instance1 = "inst-1-0001";
    private const string Instance2 = "inst-2-0002";
    private const string Wall = "wall-unique-id-0001";

    [Fact]
    public void Element_ref_returns_the_unique_id_only_for_an_element_owned_by_the_host_document()
    {
        Assert.Equal("host-wall-1", CSharpQueryElementRef.Decide(true, "host-wall-1", ownedByHost: true));
        Assert.Equal(CSharpQueryElementRef.ForeignDocument, CSharpQueryElementRef.Decide(true, Wall, ownedByHost: false));
    }

    [Theory]
    [InlineData(false, "x")]
    [InlineData(true, null)]
    [InlineData(true, "")]
    public void Element_ref_of_an_invalid_or_unidentified_element_is_the_null_marker(bool valid, string? uniqueId)
    {
        Assert.Equal(CSharpQueryElementRef.NullElement, CSharpQueryElementRef.Decide(valid, uniqueId, ownedByHost: true));
    }

    [Fact]
    public void The_foreign_marker_is_not_a_unique_id_a_linked_ref_or_a_null_marker()
    {
        Assert.NotEqual(CSharpQueryElementRef.NullElement, CSharpQueryElementRef.ForeignDocument);
        Assert.False(LinkedElementRefCodec.IsLinkedElementRef(CSharpQueryElementRef.ForeignDocument));
        Assert.False(LinkedElementRefCodec.IsLinkedElementRef(LinkedElementRefHelper.Unavailable));
        Assert.NotEqual(LinkedElementRefHelper.Unavailable, CSharpQueryElementRef.ForeignDocument);
    }

    [Fact]
    public void A_proved_pair_gets_a_linked_reference_and_never_a_bare_unique_id()
    {
        var resolver = Resolver(Probe());

        var reference = LinkedElementRefHelper.Decide(Good(Instance1), resolver);

        Assert.NotEqual(LinkedElementRefHelper.Unavailable, reference);
        Assert.True(LinkedElementRefCodec.IsLinkedElementRef(reference));
        Assert.EndsWith("." + Wall, reference, StringComparison.Ordinal);
        Assert.NotEqual(Wall, reference);
        Assert.True(resolver.Resolve(reference).IsResolved);
    }

    [Fact]
    public void Two_instances_of_one_link_yield_two_different_references_for_the_same_unique_id()
    {
        var resolver = Resolver(Probe());

        var first = LinkedElementRefHelper.Decide(Good(Instance1), resolver);
        var second = LinkedElementRefHelper.Decide(Good(Instance2), resolver);

        Assert.NotEqual(first, second);
        Assert.Equal(first, LinkedElementRefHelper.Decide(Good(Instance1), resolver));
        Assert.Equal(Instance1, resolver.Resolve(first).LinkInstanceUniqueId);
        Assert.Equal(Instance2, resolver.Resolve(second).LinkInstanceUniqueId);
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("instance_not_in_host")]
    [InlineData("link_not_loaded")]
    [InlineData("element_not_in_linked_document")]
    [InlineData("element_type")]
    [InlineData("nested_link")]
    [InlineData("element_missing")]
    [InlineData("no_instance_uid")]
    [InlineData("no_element_uid")]
    public void Every_unproved_pair_gets_the_fixed_marker(string failure)
    {
        var facts = Good(Instance1);
        facts = failure switch
        {
            "invalid" => facts with { BothValid = false },
            "instance_not_in_host" => facts with { InstanceInHost = false },
            "link_not_loaded" => facts with { LinkLoaded = false },
            "element_not_in_linked_document" => facts with { ElementInLinkedDocument = false },
            "element_type" => facts with { Kind = LinkedElementKind.ElementType },
            "nested_link" => facts with { Kind = LinkedElementKind.NestedLink },
            "element_missing" => facts with { Kind = LinkedElementKind.NotFound },
            "no_instance_uid" => facts with { InstanceUniqueId = "" },
            _ => facts with { ElementUniqueId = null },
        };

        Assert.Equal(LinkedElementRefHelper.Unavailable, LinkedElementRefHelper.Decide(facts, Resolver(Probe())));
    }

    [Fact]
    public void A_link_that_is_unloaded_or_has_no_known_source_never_gets_a_reference()
    {
        var probe = Probe();
        probe.Links[Instance1] = new LinkedLinkFacts(LinkedLinkStatus.NotLoaded, "");
        Assert.Equal(LinkedElementRefHelper.Unavailable, LinkedElementRefHelper.Decide(Good(Instance1), Resolver(probe)));

        var unknown = Probe();
        unknown.Links.Remove(Instance1);
        Assert.Equal(LinkedElementRefHelper.Unavailable, LinkedElementRefHelper.Decide(Good(Instance1), Resolver(unknown)));
    }

    [Theory]
    [InlineData(25, 3)]
    [InlineData(29, 3)]
    [InlineData(30, 3)]
    [InlineData(31, 3)]
    [InlineData(32, 6)]
    [InlineData(33, 6)]
    [InlineData(34, 6)]
    [InlineData(35, 3)]
    [InlineData(0, 3)]
    public void The_negotiated_version_alone_selects_the_read_policy(int negotiated, int expected)
    {
        Assert.Equal(expected, BridgeProtocol.ReadPolicyFor(negotiated));
    }

    [Fact]
    public void The_bridge_and_compiler_agree_on_the_policy_numbers()
    {
        Assert.Equal(CompilerProtocol.PolicyVersion, BridgeProtocol.ReadPolicyVersion);
        Assert.Equal(CompilerProtocol.LinkedReadPolicyVersion, BridgeProtocol.LinkedReadPolicyVersion);
        Assert.True(CompilerProtocol.IsReadPolicy(BridgeProtocol.ReadPolicyFor(BridgeProtocol.CurrentVersion)));
        Assert.DoesNotContain(BridgeProtocol.LinkedReadPolicyVersion, CompilerProtocol.ReservedPolicyVersions);
    }

    [Fact]
    public void Every_production_execution_site_binds_element_ref_to_its_host_document()
    {
        var root = Root();
        foreach (var relative in new[]
                 {
                     Path.Combine("src", "BimIt.Revit.Addin", "CSharpQuery", "CSharpQueryExecutionService.cs"),
                     Path.Combine("src", "BimIt.Revit.Addin", "GeneratedCSharpWrite", "GeneratedCSharpWriteService.cs"),
                 })
        {
            var text = File.ReadAllText(Path.Combine(root, relative));
            Assert.Contains("CSharpQueryElementRef.ForHost(", text, StringComparison.Ordinal);
            Assert.DoesNotContain("CSharpQueryElementRef.Reference,", text, StringComparison.Ordinal);
        }
    }

    private static LinkedPairFacts Good(string instance) =>
        new(true, true, true, true, LinkedElementKind.Element, instance, Wall);

    private static FakeProbe Probe()
    {
        var probe = new FakeProbe(Host);
        probe.Links[Instance1] = new LinkedLinkFacts(LinkedLinkStatus.Loaded, "fp-A");
        probe.Links[Instance2] = new LinkedLinkFacts(LinkedLinkStatus.Loaded, "fp-A");
        probe.Elements[(Instance1, Wall)] = LinkedElementKind.Element;
        probe.Elements[(Instance2, Wall)] = LinkedElementKind.Element;
        return probe;
    }

    private static LinkedElementResolver Resolver(FakeProbe probe) => new(new LinkedHandleRegistry(), probe);

    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "BimIt.Revit.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root was not found.");
    }

    private sealed class FakeProbe : ILinkedModelProbe
    {
        public FakeProbe(string hostDocumentId)
        {
            HostDocumentId = hostDocumentId;
        }

        public string HostDocumentId { get; }

        public Dictionary<string, LinkedLinkFacts> Links { get; } = new(StringComparer.Ordinal);

        public Dictionary<(string Instance, string Element), LinkedElementKind> Elements { get; } = new();

        public LinkedLinkFacts GetLink(string linkInstanceUniqueId) =>
            Links.TryGetValue(linkInstanceUniqueId, out var facts) ? facts : LinkedLinkFacts.Missing;

        public LinkedElementKind Classify(string linkInstanceUniqueId, string linkedElementUniqueId) =>
            Elements.TryGetValue((linkInstanceUniqueId, linkedElementUniqueId), out var kind) ? kind : LinkedElementKind.NotFound;
    }
}
