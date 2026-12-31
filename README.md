# myBlueprint PapierMirror - a .NET ProseMirror library
PapierMirror is a  [ProseMirror](https://github.com/ProseMirror/prosemirror) library written for .NET. This package is intended for server applications written in .NET to interface with frontend applications that use ProseMirror. The name comes from Papier which is the myBlueprint design language we use at myBlueprint/SpacesEDU. 

## Requirements
.NET 10.

## Sharing supported types with a ProseMirror client

Use `PapierMirrorJson.SerializeSchema` to send the registered node and mark names and their attribute definitions to the editor. Registration order is preserved. For example, a server that accepts paragraphs with bold text and links can export this schema.

```csharp
using MyBlueprint.PapierMirror;
using MyBlueprint.PapierMirror.Json;
using MyBlueprint.PapierMirror.Models.Marks;
using MyBlueprint.PapierMirror.Models.Nodes;

var schema = new Schema([new Document(), new Paragraph(), new TextNode()], [new Strong(), new Link()]);
var json = PapierMirrorJson.SerializeSchema(schema);
```

The result is a partial [ProseMirror schema spec](https://prosemirror.net/docs/ref/#model.SchemaSpec). Supply content rules on the client before constructing the schema. Add DOM parsing and rendering functions if the editor uses them.

```js
import { Schema } from "prosemirror-model";

const spec = JSON.parse(json);
spec.nodes.doc.content = "paragraph+";
spec.nodes.paragraph.content = "text*";
const schema = new Schema(spec);
```

Attributes use their camel-case JSON names or explicit `JsonPropertyName` overrides. Defaults come from fresh attribute objects, so document text and sample values on registered nodes and marks stay out of the export. A required attribute has no `default` entry. If the serializer cannot construct the attribute object without arguments, all its attributes are treated as required. An explicit `default: null` makes an attribute optional.

## Rendering with Razor
`MyBlueprint.PapierMirror.Razor` renders a PapierMirror `Node` tree with Razor components. It needs no AngleSharp DOM and no `@Html.Raw`, and Razor HTML-encodes all text and attribute values. A `doc` node renders only its children, so the output is a fragment you can drop into any page.

**Blazor**
```razor
<PapierMirrorContent Node="@document" />
```

**MVC / Razor Pages (.cshtml)**
```cshtml
<component type="typeof(PapierMirrorContent)" render-mode="Static" param-Node="Model.Body" />
```

**Outside a request (emails, PDFs, background jobs)**
```csharp
var html = await PapierMirrorRazorRenderer.RenderAsync(document);
```

### Options
Pass a `PapierMirrorRenderOptions` as the `Options` parameter, or as the second argument to `RenderAsync`:

- `NodeComponents` / `MarkComponents` replace the markup for a node or mark type, including custom types in your `Schema`. Derive from `PapierMirrorNodeComponent<TNode>` or `PapierMirrorMarkComponent<TMark>`. The component receives the node or mark and a `ChildContent` fragment.
- `UrlSanitizer` is applied to `href` and `src`. The default allows relative URLs plus `http`, `https`, `mailto` and `tel`.
- `CssValueSanitizer` is applied to values written into `style`. The default rejects values that could end a declaration or load a resource.
- `UnknownNodeBehavior` controls node types with no renderer: `RenderChildren` (the default), `Skip` or `Throw`.

```razor
<PapierMirrorContent Node="@document" Options="@(new PapierMirrorRenderOptions
{
    NodeComponents = new Dictionary<Type, Type> { [typeof(Image)] = typeof(LazyImage) },
})" />
```
