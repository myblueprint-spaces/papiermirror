using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace MyBlueprint.PapierMirror.Json;

/// <summary>
/// JSON serialization methods.
/// </summary>
public static class PapierMirrorJson
{
    private static readonly JsonSerializerOptions SchemaOptions = CreateSchemaOptions();

    /// <summary>
    /// Serializes the supported models as a partial ProseMirror schema specification.
    /// </summary>
    /// <param name="schema">The nodes and marks supported by the server.</param>
    /// <returns>JSON containing ordered node and mark specifications with their attribute definitions.</returns>
    /// <remarks>
    /// The client supplies content expressions, groups, parsing rules and rendering functions.
    /// Defaults come from fresh attribute objects, never from the registered document instances.
    /// </remarks>
    /// <exception cref="ArgumentException">A type name is registered more than once.</exception>
    public static string SerializeSchema(Schema schema)
    {
        ArgumentNullException.ThrowIfNull(schema);

        var nodes = new JsonObject();
        var marks = new JsonObject();
        foreach (var node in schema.Nodes)
        {
            nodes.Add(node.Type, CreateSpec(node.AttributeType));
        }

        foreach (var mark in schema.Marks)
        {
            if (nodes.ContainsKey(mark.Type))
            {
                throw new ArgumentException($"'{mark.Type}' cannot be both a node and a mark.", nameof(schema));
            }

            marks.Add(mark.Type, CreateSpec(mark.AttributeType));
        }

        return new JsonObject { ["nodes"] = nodes, ["marks"] = marks }.ToJsonString();
    }

    private static JsonSerializerOptions CreateSchemaOptions()
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(contract =>
        {
            if (!typeof(NodeAttributes).IsAssignableFrom(contract.Type) && !typeof(MarkAttributes).IsAssignableFrom(contract.Type))
            {
                return;
            }

            foreach (var property in contract.Properties)
            {
                var ignore = (property.AttributeProvider as MemberInfo)?.GetCustomAttribute<JsonIgnoreAttribute>();
                if (ignore?.Condition == JsonIgnoreCondition.WhenWriting)
                {
                    property.Get = null;
                }
                else if (ignore?.Condition is JsonIgnoreCondition.WhenWritingDefault or JsonIgnoreCondition.WhenWritingNull)
                {
                    // Include omitted defaults through their original property converters and number handling.
                    property.ShouldSerialize = static (_, _) => true;
                }
            }
        });

        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { TypeInfoResolver = resolver };
        options.MakeReadOnly();
        return options;
    }

    private static JsonObject CreateSpec(Type attributeType)
    {
        // Use the JSON contract to include custom wire names and attributes that are null by default.
        var contract = SchemaOptions.GetTypeInfo(attributeType);
        var instance = contract.CreateObject?.Invoke();
        var defaults = instance == null ? null : JsonSerializer.SerializeToNode(instance, contract);
        var attributes = new JsonObject();
        foreach (var property in contract.Properties)
        {
            if (property.Get == null || property.IsExtensionData)
            {
                continue;
            }

            // ProseMirror treats an absent default as required, and an explicit null as optional.
            var attribute = new JsonObject();
            if (!property.IsRequired && defaults != null)
            {
                attribute["default"] = defaults[property.Name]?.DeepClone();
            }

            attributes.Add(property.Name, attribute);
        }

        return attributes.Count == 0 ? new JsonObject() : new JsonObject { ["attrs"] = attributes };
    }

    /// <summary>
    /// Return the <see cref="JsonSerializerOptions"/> for serializing and deserializing PapierMirror documents.
    /// </summary>
    /// <param name="schema"></param>
    /// <returns><see cref="JsonSerializerOptions"/>.</returns>
    public static JsonSerializerOptions JsonOptions(Schema schema)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
        foreach (var c in GetConverters(schema))
        {
            options.Converters.Add(c);
        }

        return options;
    }

    /// <summary>
    /// Returns the <see cref="JsonSerializer"/> for the specified schema.
    /// </summary>
    /// <param name="schema"></param>
    /// <returns>An enumeration of the converters.</returns>
    public static IEnumerable<JsonConverter> GetConverters(Schema schema)
    {
        return
        [
            new NodeConverter<Node>(schema),
            new MarkConverter<Mark>(schema),
            new NodeAttributeConverter<NodeAttributes>(schema.Nodes.Select(n => n.AttributeType).Distinct()),
            new MarkAttributeConverter<MarkAttributes>(schema.Marks.Select(n => n.AttributeType).Distinct())
        ];
    }

    /// <summary>
    /// Adds the PapierMirror serializers to the <see cref="JsonSerializerOptions"/>.
    /// </summary>
    /// <param name="options"><see cref="JsonSerializerOptions"/> to modify.</param>
    /// <param name="schema">The document <see cref="Schema"/>.</param>
    /// <returns>The options to chain.</returns>
    public static JsonSerializerOptions AddPapierMirror(this JsonSerializerOptions options, Schema schema)
    {
        foreach (var c in GetConverters(schema))
        {
            options.Converters.Add(c);
        }

        return options;
    }
}