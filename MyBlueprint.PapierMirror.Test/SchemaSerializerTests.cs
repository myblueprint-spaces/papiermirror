using AngleSharp.Dom;
using MyBlueprint.PapierMirror.Json;
using MyBlueprint.PapierMirror.Models.Marks;
using MyBlueprint.PapierMirror.Models.Nodes;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MyBlueprint.PapierMirror.Test;

public class SchemaSerializerTests
{
    [Test]
    public async Task ExportsAllTypesInRegistrationOrder()
    {
        using var document = JsonDocument.Parse(PapierMirrorJson.SerializeSchema(Schema.All));
        var nodes = document.RootElement.GetProperty("nodes");
        var marks = document.RootElement.GetProperty("marks");

        using var _ = Assert.Multiple();
        await Assert.That(nodes.EnumerateObject().Select(p => p.Name).SequenceEqual(Schema.All.Nodes.Select(n => n.Type))).IsTrue();
        await Assert.That(marks.EnumerateObject().Select(p => p.Name).SequenceEqual(Schema.All.Marks.Select(m => m.Type))).IsTrue();
        await Assert.That(nodes.GetProperty("text").GetPropertyCount()).IsEqualTo(0);
        await Assert.That(marks.GetProperty("strong").GetPropertyCount()).IsEqualTo(0);
    }

    [Test]
    public async Task UsesAttributeWireNamesAndDefaultsEvenWithoutAnAttributeInstance()
    {
        using var document = JsonDocument.Parse(PapierMirrorJson.SerializeSchema(Schema.All));
        var nodes = document.RootElement.GetProperty("nodes");
        var marks = document.RootElement.GetProperty("marks");

        using var _ = Assert.Multiple();
        await Assert.That(GetDefault(nodes, "orderedList", "order").GetInt32()).IsEqualTo(1);
        await Assert.That(GetDefault(nodes, "listItem", "closed").GetBoolean()).IsFalse();
        await Assert.That(GetDefault(nodes, "heading", "textAlign").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(GetDefault(marks, "textStyle", "fontSize").ValueKind).IsEqualTo(JsonValueKind.Null);
    }

    [Test]
    public async Task ExportsOnlyTheSelectedTypesAndDoesNotReadDocumentValues()
    {
        var schema = new Schema([new TextNode { Text = "sample" }, new Heading(3, "right")],
            [new Link { Attributes = new LinkAttributes { Href = "sample" } }]);
        using var document = JsonDocument.Parse(PapierMirrorJson.SerializeSchema(schema));
        var nodes = document.RootElement.GetProperty("nodes");
        var marks = document.RootElement.GetProperty("marks");

        using var _ = Assert.Multiple();
        await Assert.That(nodes.GetPropertyCount()).IsEqualTo(2);
        await Assert.That(marks.GetPropertyCount()).IsEqualTo(1);
        await Assert.That(nodes.GetProperty("text").GetPropertyCount()).IsEqualTo(0);
        await Assert.That(GetDefault(nodes, "heading", "level").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(GetDefault(marks, "link", "href").ValueKind).IsEqualTo(JsonValueKind.Null);
    }

    [Test]
    public async Task SupportsCustomTypesWithRequiredAndIgnoredAttributes()
    {
        var schema = new Schema([new CustomNode()]);
        using var document = JsonDocument.Parse(PapierMirrorJson.SerializeSchema(schema));
        var attributes = document.RootElement.GetProperty("nodes").GetProperty("custom").GetProperty("attrs");

        using var _ = Assert.Multiple();
        await Assert.That(document.RootElement.GetProperty("marks").GetPropertyCount()).IsEqualTo(0);
        await Assert.That(attributes.GetPropertyCount()).IsEqualTo(3);
        await Assert.That(attributes.GetProperty("id").GetPropertyCount()).IsEqualTo(0);
        await Assert.That(attributes.GetProperty("displayName").GetProperty("default").GetString()).IsEqualTo("untitled");
        await Assert.That(attributes.GetProperty("rank").GetProperty("default").GetInt32()).IsEqualTo(0);
    }

    [Test]
    public async Task OmittedDefaultsUseThePropertyConverterAndNumberHandling()
    {
        var schema = new Schema([new FormattingNode()]);
        using var document = JsonDocument.Parse(PapierMirrorJson.SerializeSchema(schema));
        var nodes = document.RootElement.GetProperty("nodes");

        using var _ = Assert.Multiple();
        await Assert.That(GetDefault(nodes, "formatting", "mode").GetString()).IsEqualTo("Normal");
        await Assert.That(GetDefault(nodes, "formatting", "index").GetString()).IsEqualTo("0");

        // Serializing the schema must not change omission rules for ordinary document attributes.
        var options = PapierMirrorJson.JsonOptions(schema);
        await Assert.That(JsonSerializer.Serialize(new FormattingAttributes(), options)).IsEqualTo("{}");
    }

    [Test]
    public async Task ExportsAttributesWithoutGuessingDefaultsForParameterizedConstructors()
    {
        var schema = new Schema([], [new CustomMarkType()]);
        using var document = JsonDocument.Parse(PapierMirrorJson.SerializeSchema(schema));
        var attributes = document.RootElement.GetProperty("marks").GetProperty("custom").GetProperty("attrs");

        await Assert.That(attributes.GetProperty("name").GetPropertyCount()).IsEqualTo(0);
    }

    [Test]
    public async Task RejectsDuplicateTypeNames()
    {
        var schema = new Schema([new TextNode(), new TextNode()]);
        await Assert.That(() => PapierMirrorJson.SerializeSchema(schema)).Throws<ArgumentException>();
    }

    [Test]
    public async Task RejectsConflictingNodeAndMarkNames()
    {
        var schema = new Schema([new CustomNode()], [new CustomMarkType()]);
        await Assert.That(() => PapierMirrorJson.SerializeSchema(schema)).Throws<ArgumentException>();
    }

    private static JsonElement GetDefault(JsonElement types, string type, string attribute) =>
        types.GetProperty(type).GetProperty("attrs").GetProperty(attribute).GetProperty("default");

    private sealed class FormattingNode() : Node("formatting")
    {
        protected override Type AttributeType => typeof(FormattingAttributes);
        protected override string[] Tags => [];
        public override INode GetHtmlNode(IDocument document) => throw new NotSupportedException();
    }

    private enum DisplayMode
    {
        Normal,
        Compact
    }

    private sealed record FormattingAttributes : NodeAttributes
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        [JsonConverter(typeof(JsonStringEnumConverter<DisplayMode>))]
        public DisplayMode Mode { get; init; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        [JsonNumberHandling(JsonNumberHandling.WriteAsString)]
        public int Index { get; init; }
    }

    private sealed class CustomMarkType() : Mark("custom")
    {
        protected override Type AttributeType => typeof(CustomMarkAttributes);
        protected override string[] Tags => [];
        public override INode GetHtmlNode(IDocument document) => throw new NotSupportedException();
    }

    private sealed class CustomMarkAttributes(string name) : MarkAttributes
    {
        public string Name { get; } = name;
    }

    private sealed class CustomNode() : Node("custom")
    {
        protected override Type AttributeType => typeof(CustomAttributes);
        protected override string[] Tags => [];
        public override INode GetHtmlNode(IDocument document) => throw new NotSupportedException();
    }

    private sealed record CustomAttributes : NodeAttributes
    {
        [JsonPropertyName("id")]
        public required string Identifier { get; init; }

        public string DisplayName { get; init; } = "untitled";

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int Rank { get; init; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWriting)]
        public string? WriteOnlyNote { get; init; }

        [JsonIgnore]
        public string? InternalNote { get; init; }
    }
}