using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace BinaryVibrance.Vysara.SourceGen;

partial class XamlSourceGenerator
{
	// Coalescing for a binding read: FallbackValue / TargetNullValue, then string/null-value-type defaults.
	private static string CoalesceRead(string read, ITypeSymbol leafType, string? fallback, string? targetNull)
	{
		if (targetNull is not null && fallback is not null) return $"({read}) ?? ({targetNull}) ?? ({fallback})";
		if (targetNull is not null) return $"({read}) ?? ({targetNull})";
		if (fallback is not null) return $"({read}) ?? ({fallback})";
		if (leafType.SpecialType == SpecialType.System_String) return $"({read}) ?? string.Empty";
		if (read.Contains("?.") && leafType.IsValueType) return $"({read}) ?? default";
		return read;
	}

	// Parse "{TemplateBinding Prop}" — inner = "TemplateBinding Prop".
	private static bool TryParseTemplateBinding(string inner, out string sourceProp)
	{
		sourceProp = "";
		var t = inner.Trim();
		if (!t.StartsWith("TemplateBinding", StringComparison.Ordinal))
			return false;
		var rest = t.Substring("TemplateBinding".Length).Trim();
		if (rest.Length == 0 || !IsIdentifier(rest))
			return false;
		sourceProp = rest;
		return true;
	}

	// A type named in an attribute value (x:DataType, TargetType, an x:Static owner): `prefix:Name` resolves through the
	// prefix's XML namespace in scope at `context`; otherwise a full CLR name, then a name in the default namespace.
	private static INamedTypeSymbol? ResolveTypeName(Gen gen, XElement context, string? raw)
	{
		if (string.IsNullOrWhiteSpace(raw))
			return null;
		var name = raw!.Trim();
		var colon = name.IndexOf(':');
		if (colon >= 0)
		{
			var ns = context.GetNamespaceOfPrefix(name.Substring(0, colon));
			if (ns == X)
				return XamlIntrinsicType(gen.Compilation, name.Substring(colon + 1));
			return ns is null ? null : ResolveType(gen.Compilation, ns, name.Substring(colon + 1));
		}
		return gen.Compilation.GetTypeByMetadataName(name) ?? ResolveType(gen.Compilation, name);
	}

	// The XAML language's own types, as WinUI names them under the x: prefix (x:DataType="x:String" for a list of strings).
	private static INamedTypeSymbol? XamlIntrinsicType(Compilation c, string name) => name switch
	{
		"String" => c.GetSpecialType(SpecialType.System_String),
		"Boolean" => c.GetSpecialType(SpecialType.System_Boolean),
		"Int32" => c.GetSpecialType(SpecialType.System_Int32),
		"Int64" => c.GetSpecialType(SpecialType.System_Int64),
		"Single" => c.GetSpecialType(SpecialType.System_Single),
		"Double" => c.GetSpecialType(SpecialType.System_Double),
		"Object" => c.GetSpecialType(SpecialType.System_Object),
		_ => null,
	};

	// A fully-qualified (global::-rooted) reference to a symbol — a type for `new`/casts or a member for a field
	// access — so generated code never depends on the consuming file's usings or risks namespace shadowing.
	private static string Fq(ISymbol symbol) => symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

	// A target type for an `as` cast: `as` needs a nullable target, so a reference type drops its `?` annotation
	// (a value type keeps `T?`, which is itself the legal nullable form).
	private static string AsCastType(ITypeSymbol type)
	{
		var display = Fq(type);
		return type.IsReferenceType && display.EndsWith("?", StringComparison.Ordinal)
			? display.Substring(0, display.Length - 1)
			: display;
	}

	// Find a dependency-property static field by the "<Name>Property" convention (walking the base chain).
	private static IFieldSymbol? FindDependencyProperty(INamedTypeSymbol type, string name)
	{
		var fieldName = name + "Property";
		for (INamedTypeSymbol? t = type; t is not null; t = t.BaseType)
		{
			var f = t.GetMembers(fieldName).OfType<IFieldSymbol>().FirstOrDefault(f => f.IsStatic);
			if (f is not null)
				return f;
		}
		return null;
	}

	// The value type of a dependency-property field declared as DependencyProperty<TOwner, TValue>; null when it is
	// declared as the untyped base, whose value type the generator cannot see.
	private static ITypeSymbol? DependencyValueType(IFieldSymbol field) =>
		field.Type is INamedTypeSymbol { Name: "DependencyProperty", TypeArguments.Length: 2 } typed ? typed.TypeArguments[1] : null;

	private static bool NeedsField(INamedTypeSymbol type, XElement el)
	{
		foreach (var attr in el.Attributes())
		{
			if (attr.IsNamespaceDeclaration || attr.Name.Namespace == X)
				continue;
			// An {x:Bind} or a {vysara:RootBind} on any property, an attached one included (a vysara: one and the application's own
			// too), is pushed into the element later, through a field. Foreign and design-time attributes are skipped, so they
			// make none.
			var ns = attr.Name.Namespace;
			if ((ns == XNamespace.None || HasTypes(ns) && attr.Name.LocalName.Contains('.'))
				&& IsMarkup(attr.Value, out var inner) && (inner.TrimStart().StartsWith("x:Bind") || ParseRootBind(el, inner) is not null)
				&& !IsIgnorable(el, ns))
				return true;
			if (ns != XNamespace.None || attr.Name.LocalName.Contains('.'))
				continue;
			if (FindEvent(type, attr.Name.LocalName) is not null)
				return true;
		}
		return false;
	}

	private static bool IsMarkup(string value, out string inner)
	{
		var t = value.Trim();
		if (t.Length >= 2 && t[0] == '{' && t[t.Length - 1] == '}')
		{
			inner = t.Substring(1, t.Length - 2).Trim();
			return true;
		}
		inner = "";
		return false;
	}

	// Parse "{StaticResource key}" — inner = "StaticResource key".
	private static bool TryParseStaticResource(string inner, out string key)
	{
		key = "";
		var trimmed = inner.Trim();
		if (!trimmed.StartsWith("StaticResource", StringComparison.Ordinal))
			return false;
		var rest = trimmed.Substring("StaticResource".Length).Trim();
		if (rest.Length == 0 || !IsIdentifier(rest))
			return false;
		key = rest;
		return true;
	}

	// An {x:Bind} as written: a path (empty for a template's item itself), or a function and its argument paths; its
	// options. OutsideSubset marks a WinUI form Vysara doesn't build (Converter=, BindBack=, a literal argument…); Error
	// says why it is malformed.
	private sealed class XBindSpec
	{
		public PathSpec Path { get; set; } = PathSpec.Empty;
		// The method a function binding calls: a path from the root to it ("Format", "ViewModel.Format"), or
		// "prefix:Type.Method" for a static method named through its type's xmlns prefix.
		public string? Function { get; set; }
		public List<PathSpec> Arguments { get; } = [];
		public bool OneWay { get; set; }
		public bool TwoWay { get; set; }
		public string? Fallback { get; set; }
		public string? TargetNull { get; set; }
		public bool OutsideSubset { get; set; }
		public string? Error { get; set; }
		// A {vysara:RootBind}: its paths start at the view's root, the x:Class instance, even inside a DataTemplate.
		public bool FromRoot { get; set; }
	}

	// A path as an {x:Bind} writes it: members read from the binding's root (ViewModel.Name), or, where Owner is set, from
	// a static member of the type it names through its xmlns prefix ("local:Settings", for local:Settings.Current.Name), as
	// WinUI's x:Bind takes them.
	private sealed record PathSpec(string? Owner, string[] Segments)
	{
		public static readonly PathSpec Empty = new(null, []);

		public int Length => Segments.Length;

		public override string ToString() => Owner is null ? string.Join(".", Segments) : $"{Owner}.{string.Join(".", Segments)}";
	}

	// Parse "x:Bind [path | function(path, …)][, Mode=OneTime|OneWay|TwoWay][, FallbackValue=X][, TargetNullValue=Y]";
	// null when `inner` is not an x:Bind at all. A path is a dotted member chain of any depth (Property, A.B.C.D), read with
	// every reference-typed intermediate null-conditional so a null anywhere up the chain falls back rather than throwing;
	// one may start at a static member of a type named through its xmlns prefix (local:Settings.Current.Name).
	// A function names a method as WinUI's function bindings do, by a path from the root (Format, ViewModel.Format) or as a
	// static method through its type's xmlns prefix (local:Format.Percent), and takes paths; commas between its arguments
	// are its own, not the options'.
	private static XBindSpec? ParseXBind(string inner)
	{
		var text = inner.Trim();
		if (!text.StartsWith("x:Bind", StringComparison.Ordinal))
			return null;
		var rest = text.Substring("x:Bind".Length);
		if (rest.Length > 0 && !char.IsWhiteSpace(rest[0]) && rest[0] != ',')
			return null;
		return ParseBindBody(rest, new XBindSpec());
	}

	// Parse "prefix:RootBind [path | prefix:Type.Method(path, …)][, Mode=…][, FallbackValue=X][, TargetNullValue=Y]", where
	// `prefix` is mapped to Vysara's extension namespace where `el` is: {x:Bind}'s grammar and defaults, its paths starting
	// at the view's root rather than at a template's item. Null when `inner` is not one.
	private static XBindSpec? ParseRootBind(XElement el, string inner) =>
		ExtensionMarkup(el, inner, out var rest) == "RootBind" ? ParseBindBody(rest, new XBindSpec { FromRoot = true }) : null;

	// The name of the markup extension `inner` starts with, where its prefix is mapped to Vysara's extension namespace on
	// `el` ("RootBind" for {vysara:RootBind ViewModel.Save}), and `rest`, what follows the name; null where it is not one.
	private static string? ExtensionMarkup(XElement el, string inner, out string rest)
	{
		rest = "";
		var text = inner.Trim();
		var end = 0;
		while (end < text.Length && !char.IsWhiteSpace(text[end]) && text[end] != ',')
			end++;
		var colon = text.IndexOf(':');
		if (colon <= 0 || colon >= end || !IsIdentifier(text.Substring(0, colon)) || el.GetNamespaceOfPrefix(text.Substring(0, colon)) != ExtensionNs)
			return null;
		rest = text.Substring(end);
		return text.Substring(colon + 1, end - colon - 1);
	}

	// Markup the generator doesn't build: a name Vysara's extension namespace doesn't hold ({vysara:Bind …}) is VYSARA022,
	// as an element or attached property it doesn't hold is; anything else is VYSARA007.
	private static void ReportUnsupportedMarkup(Gen gen, XAttribute attr, string inner)
	{
		if (ExtensionMarkup(attr.Parent!, inner, out _) is { } name)
			gen.Report(UnknownExtensionMember, attr, name);
		else
			gen.Report(UnsupportedMarkup, attr, attr.Value.Trim());
	}

	// What follows an {x:Bind}'s or a {vysara:RootBind}'s name, parsed into `spec`.
	private static XBindSpec ParseBindBody(string rest, XBindSpec spec)
	{
		if (SplitTopLevel(rest) is not { } parts)
		{
			spec.Error = "its parentheses don't match";
			return spec;
		}
		// The first part is the path, unless it is already an option ({x:Bind Mode=OneWay}, the item itself).
		var head = parts[0].Trim();
		var firstOption = 1;
		if (head.IndexOf('=') >= 0 && head.IndexOf('(') < 0)
		{
			head = "";
			firstOption = 0;
		}

		var open = head.IndexOf('(');
		if (open >= 0)
		{
			var name = head.Substring(0, open).Trim();
			var colon = name.IndexOf(':');
			var dot = name.LastIndexOf('.');
			if (!head.EndsWith(")", StringComparison.Ordinal))
				spec.Error = "a function's arguments end with ')'";
			else if (colon < 0 ? ParsePath(name) is null : colon == 0 || dot < colon || !IsIdentifier(name.Substring(0, colon)) || ParsePath(name.Substring(colon + 1)) is null)
				spec.Error = $"a function is a method named by a path from the root, as Format(Level) or ViewModel.Format(Level), or a static method named with its type's xmlns prefix, as local:Format.Percent(Level); '{name}' is not";
			else
			{
				spec.Function = name;
				var argumentText = head.Substring(open + 1, head.Length - open - 2);
				if (argumentText.Trim().Length > 0)
				{
					foreach (var argument in SplitTopLevel(argumentText)!)
					{
						if (ParseBindPath(argument.Trim()) is { } argumentPath)
							spec.Arguments.Add(argumentPath);
						else
							spec.OutsideSubset = true; // a literal, a cast or a nested call: WinUI takes them, Vysara takes paths
					}
				}
			}
		}
		else if (head.Length > 0)
		{
			if (ParseBindPath(head) is { } path)
				spec.Path = path;
			else
				spec.Error = $"'{head}' is not a property path (members from the page or item, as ViewModel.Name, or from a static member through its type's xmlns prefix, as local:Settings.Current.Name)";
		}

		for (var i = firstOption; i < parts.Count; i++)
		{
			var eq = parts[i].IndexOf('=');
			if (eq < 0)
			{
				spec.Error ??= $"'{parts[i].Trim()}' is not an option (Mode=, FallbackValue= or TargetNullValue=)";
				continue;
			}
			var key = parts[i].Substring(0, eq).Trim();
			var value = parts[i].Substring(eq + 1).Trim();
			switch (key)
			{
				case "Mode" when value == "OneTime":
					break;
				case "Mode" when value == "OneWay":
					spec.OneWay = true;
					break;
				case "Mode" when value == "TwoWay":
					spec.OneWay = spec.TwoWay = true;
					break;
				case "Mode":
					spec.Error ??= $"Mode is OneTime, OneWay or TwoWay, not '{value}'";
					break;
				case "FallbackValue":
					spec.Fallback = value;
					break;
				case "TargetNullValue":
					spec.TargetNull = value;
					break;
				default:
					spec.OutsideSubset = true; // Converter=, BindBack= and the rest
					break;
			}
		}
		return spec;
	}

	// A dotted member chain (A, A.B.C), or null when it isn't one.
	private static string[]? ParsePath(string text)
	{
		var segments = text.Split('.');
		return segments.All(IsIdentifier) ? segments : null;
	}

	// An {x:Bind} path: a dotted member chain from the binding's root (A.B.C), or one that starts at a type named through
	// its xmlns prefix, then a static member of it and any members after (local:Settings.Current.Name); null when it is
	// neither.
	private static PathSpec? ParseBindPath(string text)
	{
		var colon = text.IndexOf(':');
		if (colon < 0)
			return ParsePath(text) is { } path ? new PathSpec(null, path) : null;
		var prefix = text.Substring(0, colon);
		var segments = text.Substring(colon + 1).Split('.');
		if (!IsIdentifier(prefix) || segments.Length < 2 || !segments.All(IsIdentifier))
			return null;
		return new PathSpec($"{prefix}:{segments[0]}", segments.Skip(1).ToArray());
	}

	// `text` split at its commas outside parentheses; null when its parentheses don't match.
	private static List<string>? SplitTopLevel(string text)
	{
		var parts = new List<string>();
		var depth = 0;
		var start = 0;
		for (var i = 0; i < text.Length; i++)
		{
			switch (text[i])
			{
				case '(':
					depth++;
					break;
				case ')' when --depth < 0:
					return null;
				case ',' when depth == 0:
					parts.Add(text.Substring(start, i - start));
					start = i + 1;
					break;
			}
		}
		if (depth != 0)
			return null;
		parts.Add(text.Substring(start));
		return parts;
	}

	private static string Quote(string s) => SyntaxFactory.Literal(s).ToString();

	private static string Fmt(double value) => value.ToString("R", CultureInfo.InvariantCulture);

	private static bool IsHex(string s)
	{
		foreach (var c in s)
			if (!Uri.IsHexDigit(c))
				return false;
		return true;
	}

	private static int Hex(string s, int i) => Convert.ToInt32(s.Substring(i, 2), 16);

	private static bool IsIdentifier(string s)
	{
		if (s.Length == 0 || !(char.IsLetter(s[0]) || s[0] == '_'))
			return false;
		foreach (var c in s)
		{
			if (!(char.IsLetterOrDigit(c) || c == '_'))
				return false;
		}
		return true;
	}

	private static bool TryResolvePath(INamedTypeSymbol? pageType, string[] path, out ITypeSymbol[] resultTypes, out ITypeSymbol leafType)
	{
		resultTypes = [];
		leafType = null!;
		if (pageType is null)
			return false;
		var types = new ITypeSymbol[path.Length];
		ITypeSymbol cur = pageType;
		for (var i = 0; i < path.Length; i++)
		{
			if (cur is not INamedTypeSymbol named || FindReadable(named, path[i]) is not { } memberType)
				return false;
			types[i] = memberType;
			cur = memberType;
		}
		resultTypes = types;
		leafType = types[types.Length - 1];
		return true;
	}

	private static ITypeSymbol? FindReadable(INamedTypeSymbol type, string name)
	{
		for (INamedTypeSymbol? t = type; t is not null; t = t.BaseType)
		{
			var p = t.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault(p => p.GetMethod is not null);
			if (p is not null)
				return p.Type;
			var f = t.GetMembers(name).OfType<IFieldSymbol>().FirstOrDefault();
			if (f is not null)
				return f.Type;
		}
		return null;
	}

	private static IEventSymbol? FindEvent(INamedTypeSymbol type, string name)
	{
		for (INamedTypeSymbol? t = type; t is not null; t = t.BaseType)
		{
			var e = t.GetMembers(name).OfType<IEventSymbol>().FirstOrDefault();
			if (e is not null)
				return e;
		}
		return null;
	}

	private static string? ExtractEventHandler(Gen gen, XAttribute attr, string value)
	{
		if (!IsMarkup(value, out var inner))
			return value.Trim();
		if (inner.TrimStart().StartsWith("x:Bind"))
		{
			var h = inner.Substring(inner.IndexOf("x:Bind", StringComparison.Ordinal) + "x:Bind".Length).Trim();
			if (IsIdentifier(h))
				return h;
		}
		gen.Report(UnsupportedMarkup, attr, value.Trim());
		return null;
	}

	// Whether the page declares `handler` as a method the event's delegate binds to, as C# binds `this.handler` to it: an
	// instance method the page can reach, with as many parameters, each passed the same way (by value, ref, out or in) and
	// taking the delegate's argument (so an (object, RoutedEventArgs) handler binds to an event whose args derive from
	// RoutedEventArgs), and returning what the delegate returns. A generic handler is left to C#'s inference.
	private static bool HandlerSignatureOk(Gen gen, string handler, IEventSymbol evt)
	{
		if (gen.PageType is null || (evt.Type as INamedTypeSymbol)?.DelegateInvokeMethod is not { } invoke)
			return true;
		for (INamedTypeSymbol? t = gen.PageType; t is not null; t = t.BaseType)
		{
			foreach (var m in t.GetMembers(handler).OfType<IMethodSymbol>())
			{
				if (!m.IsStatic && m.Parameters.Length == invoke.Parameters.Length
					&& gen.Compilation.IsSymbolAccessibleWithin(m, gen.PageType) && (m.IsGenericMethod || Binds(m)))
					return true;
			}
		}
		return false;

		bool Binds(IMethodSymbol m)
		{
			for (var i = 0; i < m.Parameters.Length; i++)
			{
				var (from, to) = (invoke.Parameters[i], m.Parameters[i]);
				if (from.RefKind != to.RefKind || !Converts(from.Type, to.Type, exactly: from.RefKind != RefKind.None))
					return false;
			}
			return invoke.ReturnsVoid ? m.ReturnsVoid : !m.ReturnsVoid && Converts(m.ReturnType, invoke.ReturnType, exactly: false);
		}

		bool Converts(ITypeSymbol from, ITypeSymbol to, bool exactly)
		{
			var conversion = gen.Compilation.ClassifyCommonConversion(from, to);
			return conversion.IsIdentity || (!exactly && conversion.IsImplicit && conversion.IsReference);
		}
	}

	// The parameter types a handler for `evt` takes, as a reader writes them: "object, RoutedEventArgs".
	private static string HandlerParameters(IEventSymbol evt) =>
		(evt.Type as INamedTypeSymbol)?.DelegateInvokeMethod is { } invoke
			? string.Join(", ", invoke.Parameters.Select(static p => p.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)))
			: "object, RoutedEventArgs";

	// The CLR namespaces the default XAML namespace maps to, searched in order, as WinUI's maps Microsoft.UI.Xaml and its
	// .Controls, .Media, .Shapes, .Documents and .Media.Animation namespaces.
	private static readonly string[] UiNamespaces =
		["BinaryVibrance.Vysara.Controls", "BinaryVibrance.Vysara", "BinaryVibrance.Vysara.Media", "BinaryVibrance.Vysara.Shapes", "BinaryVibrance.Vysara.Documents", "BinaryVibrance.Vysara.Animation"];

	// The CLR namespace the extension XAML namespace maps to: Vysara-only attached properties and types.
	private const string ExtensionsNamespace = "BinaryVibrance.Vysara.Extensions";

	private const string UsingScheme = "using:";

	// A type named in markup under XML namespace `ns`: the default namespace searches UiNamespaces, the extension
	// namespace BinaryVibrance.Vysara.Extensions, and a `using:Some.Namespace` declaration that CLR namespace. Null otherwise.
	private static INamedTypeSymbol? ResolveType(Compilation c, XNamespace ns, string name)
	{
		if (ns == Ui || ns == XNamespace.None)
		{
			foreach (var clr in UiNamespaces)
			{
				if (c.GetTypeByMetadataName($"{clr}.{name}") is { } type)
					return type;
			}
			return null;
		}
		if (ns == ExtensionNs)
			return c.GetTypeByMetadataName($"{ExtensionsNamespace}.{name}");
		return ns.NamespaceName.StartsWith(UsingScheme, StringComparison.Ordinal)
			? c.GetTypeByMetadataName($"{ns.NamespaceName.Substring(UsingScheme.Length)}.{name}")
			: null;
	}

	// Whether ResolveType finds types in `ns`; an XML namespace that it finds none in is foreign.
	private static bool HasTypes(XNamespace ns) =>
		ns == Ui || ns == XNamespace.None || ns == ExtensionNs || ns.NamespaceName.StartsWith(UsingScheme, StringComparison.Ordinal);

	// Whether markup in `ns` is ignorable where `context` sits: the markup-compatibility namespace itself, or one whose
	// prefix an mc:Ignorable on `context` or an ancestor lists (typically the d: design-time namespace).
	private static bool IsIgnorable(XElement context, XNamespace ns)
	{
		if (ns == MarkupCompatibility)
			return true;
		for (var el = context; el is not null; el = el.Parent)
		{
			if (el.Attribute(MarkupCompatibility + "Ignorable") is not { } ignorable)
				continue;
			foreach (var prefix in ignorable.Value.Split(Whitespace, StringSplitOptions.RemoveEmptyEntries))
			{
				if (el.GetNamespaceOfPrefix(prefix) == ns)
					return true;
			}
		}
		return false;
	}

	private static readonly char[] Whitespace = [' ', '\t', '\r', '\n'];

	// A type named in the default XAML namespace.
	private static INamedTypeSymbol? ResolveType(Compilation c, string name) => ResolveType(c, Ui, name);

	private static IPropertySymbol? FindProperty(INamedTypeSymbol type, string name)
	{
		for (INamedTypeSymbol? t = type; t is not null; t = t.BaseType)
		{
			var p = t.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault(p => p.SetMethod is not null);
			if (p is not null)
				return p;
		}
		return null;
	}

	private static ContentTarget? ContainerKind(INamedTypeSymbol type)
	{
		// 1. Honour [ContentProperty(Name = "…")] declared on the type or its nearest decorated base.
		for (INamedTypeSymbol? t = type; t is not null; t = t.BaseType)
		{
			var attr = t.GetAttributes().FirstOrDefault(a => a.AttributeClass?.Name == "ContentPropertyAttribute");
			if (attr is null)
				continue;
			var name = attr.NamedArguments.FirstOrDefault(kv => kv.Key == "Name").Value.Value as string
				?? (attr.ConstructorArguments.Length == 1 ? attr.ConstructorArguments[0].Value as string : null);
			return !string.IsNullOrEmpty(name) && FindAnyProperty(type, name!) is { } prop
				? new ContentTarget(name!, IsAddable(prop.Type))
				: null; // declared but unresolvable — no content model
		}

		// 2. Fall back to the historical name convention for undecorated controls.
		foreach (var name in new[] { "Children", "Child", "Content" })
			for (INamedTypeSymbol? t = type; t is not null; t = t.BaseType)
				if (t.GetMembers(name).OfType<IPropertySymbol>().Any())
					return new ContentTarget(name, name == "Children");
		return null;
	}

	// Any property by name (settable or get-only collection), walking the base chain.
	private static IPropertySymbol? FindAnyProperty(INamedTypeSymbol type, string name)
	{
		for (INamedTypeSymbol? t = type; t is not null; t = t.BaseType)
		{
			var p = t.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault();
			if (p is not null)
				return p;
		}
		return null;
	}

	// A content property is a collection (we append children to it) when its type exposes a one-argument Add — on the
	// type, a base, or an implemented interface (IList<T> etc.). Otherwise it is a single slot we assign.
	private static bool IsAddable(ITypeSymbol type)
	{
		for (var t = type as INamedTypeSymbol; t is not null; t = t.BaseType)
			if (HasAdd(t))
				return true;
		foreach (var i in type.AllInterfaces)
			if (HasAdd(i))
				return true;
		return false;

		static bool HasAdd(INamedTypeSymbol t) =>
			t.GetMembers("Add").OfType<IMethodSymbol>().Any(m => m is { MethodKind: MethodKind.Ordinary, Parameters.Length: 1 });
	}

	// The types a child element may be to go into `target` on `owner`: what each Add of a collection that can be called with
	// one argument takes, or the property's own type. Empty where they don't tell (a generic Add or a params one), which the
	// C# compiler then checks.
	private static List<ITypeSymbol> ContentItemTypes(INamedTypeSymbol owner, ContentTarget target)
	{
		if (FindAnyProperty(owner, target.Name) is not { } prop)
			return [];
		if (!target.IsCollection)
			return [prop.Type];
		var adds = new List<IMethodSymbol>();
		for (var t = prop.Type as INamedTypeSymbol; t is not null; t = t.BaseType)
			adds.AddRange(Adds(t));
		// An interface's bases are the interfaces it extends, each with Adds of its own.
		if (adds.Count == 0 || prop.Type.TypeKind == TypeKind.Interface)
			adds.AddRange(prop.Type.AllInterfaces.SelectMany(Adds));
		return adds.Any(static add => add.IsGenericMethod || add.Parameters[0].IsParams)
			? []
			: [.. adds.Select(static add => add.Parameters[0].Type).Distinct<ITypeSymbol>(SymbolEqualityComparer.Default)];

		static IEnumerable<IMethodSymbol> Adds(INamedTypeSymbol t) =>
			t.GetMembers("Add").OfType<IMethodSymbol>().Where(static m => m is { MethodKind: MethodKind.Ordinary, Parameters.Length: > 0 }
				&& m.Parameters.Skip(1).All(static p => p.IsOptional || p.IsParams));
	}

	// Whether `child` is of a type that `target` on `owner` can't take, reported where it is written rather than left to a C#
	// error in generated code.
	private static bool ReportWrongChild(Gen gen, INamedTypeSymbol owner, ContentTarget target, XElement child)
	{
		var types = ContentItemTypes(owner, target);
		if (types.Count == 0
			|| ResolveType(gen.Compilation, child.Name.Namespace == XNamespace.None ? Ui : child.Name.Namespace, child.Name.LocalName) is not { } childType
			|| types.Any(type => gen.Compilation.ClassifyConversion(childType, type).IsImplicit))
			return false;
		gen.Report(WrongChildType, child, owner.Name, childType.Name, target.Name,
			string.Join(" or ", types.Select(static type => type.Name)) + NameTheBase(gen, childType, [.. types]));
		return true;
	}

	// Whether markup can build an element of `type`: a class that isn't abstract or a struct, with a parameterless
	// constructor the generated class can call (a struct has one unless it declares its own).
	private static bool IsConstructible(Gen gen, INamedTypeSymbol type)
	{
		if (type is not { IsAbstract: false, IsStatic: false, TypeKind: TypeKind.Class or TypeKind.Struct })
			return false;
		return type.InstanceConstructors.FirstOrDefault(c => c.Parameters.Length == 0) is { } constructor
			? gen.Compilation.IsSymbolAccessibleWithin(constructor, GeneratedClass(gen))
			: type.TypeKind == TypeKind.Struct;
	}

	// Why generated code can't assign `prop` on an element of `receiverType`, or null when it can: its setter must be
	// accessible from the generated class, as Compilation.IsSymbolAccessibleWithin judges it, and not init-only. `onThis`
	// is an unsealed root, which the generated class derives from and assigns through `this`, so a protected setter is
	// reached too. The compilation the generator reads holds only the code-behind's half of the class, which needn't name
	// the root type as its base, so a protected setter on `this` is allowed by its accessibility when that half doesn't.
	private static string? UnassignableReason(Gen gen, IPropertySymbol prop, INamedTypeSymbol receiverType, bool onThis)
	{
		if (prop.SetMethod is not { } set)
			return " (it has no setter)";
		if (set.IsInitOnly)
			return " (its setter is init-only, which runs only while an object is constructed)";
		if (gen.Compilation.IsSymbolAccessibleWithin(set, GeneratedClass(gen), onThis ? gen.PageType : receiverType))
			return null;
		if (onThis && set.DeclaredAccessibility switch
		{
			Accessibility.Protected or Accessibility.ProtectedOrInternal => true,
			Accessibility.ProtectedAndInternal => set.ContainingAssembly.GivesAccessTo(gen.Compilation.Assembly),
			_ => false,
		})
			return null;
		return $" (its {set.DeclaredAccessibility.ToString().ToLowerInvariant()} setter isn't accessible from the generated class)";
	}

	// What generated code is compiled within, for accessibility: the view's class where the code-behind declares it, else
	// the view's assembly.
	private static ISymbol GeneratedClass(Gen gen) => (ISymbol?)gen.PageType ?? gen.Compilation.Assembly;

	// An attached property set as an attribute — `Grid.Row="0"`, or `vysara:Owner.Prop="…"` from the extension namespace:
	// a call to the owner type's static Set<Prop>(element, value), the value converted for the setter's parameter type or
	// produced by a value markup extension. Anything that does not resolve is reported as an error.
	private static void EmitAttachedProperty(Gen gen, Scope scope, string targetVar, INamedTypeSymbol targetType, HashSet<ISymbol> given, XAttribute attr)
	{
		var ns = attr.Name.Namespace == XNamespace.None ? Ui : attr.Name.Namespace;
		var local = attr.Name.LocalName;
		var dot = local.IndexOf('.');
		var ownerName = dot > 0 ? local.Substring(0, dot) : local;
		var property = dot > 0 ? local.Substring(dot + 1) : "";
		if (FindAttachedSetter(gen, ns, ownerName, property, out var owner) is not { } setter)
		{
			if (ns == ExtensionNs)
				gen.Report(UnknownExtensionMember, attr, local);
			else if (owner is null)
				gen.Report(UnknownElement, attr, ownerName);
			else
				gen.Report(UnknownProperty, attr, owner.ToDisplayString(), property);
			return;
		}
		if (!AttachesTo(setter, targetType))
		{
			ReportUnknownProperty(gen, attr, targetType, local, setter.Parameters[0].Type);
			return;
		}
		ReportIfGiven(gen, given, attr, targetType, setter);

		var valueType = setter.Parameters[1].Type;
		if (IsMarkup(attr.Value, out var bound) && (ParseXBind(bound) ?? ParseRootBind(attr.Parent!, bound)) is { } spec)
		{
			if (spec.OutsideSubset)
				gen.Report(UnsupportedMarkup, attr, attr.Value.Trim());
			else if (spec.Error is { } why)
				gen.Report(BadXBind, attr, attr.Value.Trim(), why);
			else
				EmitXBind(gen, scope, attr, targetVar, targetType, new BindTarget(local, valueType, setter, $"{Fq(owner!)}.{setter.Name}"), spec);
			return;
		}

		string? code;
		if (!IsMarkup(attr.Value, out var inner))
			code = ConvertOrReport(gen, attr, valueType, attr.Value, local);
		else if (!TryMarkupValue(gen, scope, attr, targetVar, inner, valueType, local, out code))
		{
			ReportUnsupportedMarkup(gen, attr, inner);
			return;
		}
		if (code is not null)
			EmitAttachedSet(gen, scope, attr, owner!, setter, targetVar, code);
	}

	// Whether an attached property set through `setter` can be set on an object of `target`: the setter's first
	// parameter, what it sets the property on, is that type or a base of it (Canvas.SetLeft takes any UIElement,
	// vysara:StrokeTrim.SetEnd only a Shape).
	private static bool AttachesTo(IMethodSymbol setter, INamedTypeSymbol target)
	{
		if (setter.Parameters[0].Type is not INamedTypeSymbol holder)
			return true;
		holder = (INamedTypeSymbol)holder.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
		for (INamedTypeSymbol? t = target; t is not null; t = t.BaseType)
		{
			if (SymbolEqualityComparer.Default.Equals(t, holder))
				return true;
		}
		return holder.TypeKind == TypeKind.Interface && target.AllInterfaces.Contains(holder, SymbolEqualityComparer.Default);
	}

	// Whether an attached property set through `setter` can be set on the elements a style for `target` styles. A view needn't
	// name its base in its code-behind, the only half of it the generator can see: this view's is its root's type, and another
	// view's can't be told here, so that one is let through, and throws as the style is applied if it can't take the property.
	private static bool AttachesToStyled(Gen gen, IMethodSymbol setter, INamedTypeSymbol target)
	{
		if (AttachesTo(setter, target))
			return true;
		return WithUnseenBase(gen, target) is { } view && (!SymbolEqualityComparer.Default.Equals(view, gen.PageType)
			|| gen.RootType is { IsSealed: false } root && AttachesTo(setter, root));
	}

	// Whether the elements a style for `target` styles may have an ordinary property `declaring` declares, with a view's base
	// found, or let through, as above. No view is of a sealed type.
	private static bool StyledMayHave(Gen gen, INamedTypeSymbol target, INamedTypeSymbol declaring)
	{
		if (InheritsFrom(target, declaring))
			return true;
		if (declaring.IsSealed)
			return false;
		return WithUnseenBase(gen, target) is { } view && (!SymbolEqualityComparer.Default.Equals(view, gen.PageType)
			|| gen.RootType is { IsSealed: false } root && InheritsFrom(root, declaring));
	}

	// The class that `type` is, or derives from, which may have a base the generator can't see: one of the view's own assembly
	// that names no base, as a view's code-behind may leave to its markup. Null where every base of `type` is seen.
	private static INamedTypeSymbol? WithUnseenBase(Gen gen, INamedTypeSymbol type)
	{
		var last = type;
		while (last.BaseType is { SpecialType: not SpecialType.System_Object } named)
			last = named;
		return last.BaseType is not null && SymbolEqualityComparer.Default.Equals(last.ContainingAssembly, gen.Compilation.Assembly) ? last : null;
	}

	// What an error about `type` adds where the reason for it may be that the generator can't see the base of a view: how to
	// have it seen, which takes a root that a class can derive from. `wanted` are the types that `type` has to be one of, where
	// the markup says. Empty where naming a base would not help: `type` is no view's, or no view is one of `wanted`.
	private static string NameTheBase(Gen gen, INamedTypeSymbol type, params ITypeSymbol[] wanted) =>
		MayBeView(gen, type) && WithUnseenBase(gen, type) is { IsStatic: false } view && (wanted.Length == 0 || wanted.Any(w => MayDeriveFrom(gen, view, w)))
			? $"; if {view.Name} is a view, name its root's type as its base class in its code-behind, which is all that another view sees of it (partial class {view.Name} : ContentControl); a root of a sealed type, such as a Grid, has to go in a ContentControl first"
			: "";

	// Whether `view`, whose base the generator can't see, may turn out to be a `wanted`: an interface, or a class that isn't
	// sealed, doesn't derive from the view itself, and is an element, a base of every element, or another such view.
	private static bool MayDeriveFrom(Gen gen, INamedTypeSymbol view, ITypeSymbol wanted) =>
		wanted.TypeKind == TypeKind.Interface
		|| wanted is INamedTypeSymbol { TypeKind: TypeKind.Class, IsSealed: false } named && !IsAssignableTo(named, view)
			&& gen.Compilation.GetTypeByMetadataName("BinaryVibrance.Vysara.UIElement") is { } uiElement
			&& (IsAssignableTo(named, uiElement) || IsAssignableTo(uiElement, named) || MayBeView(gen, named));

	// Report that `type` has no settable property `property`. `holder` is the type that has it, or that it is attached to,
	// where the markup says. One that `type` is seen to have has no setter, whatever its base is.
	private static void ReportUnknownProperty(Gen gen, XObject at, INamedTypeSymbol type, string property, ITypeSymbol? holder = null)
	{
		if (FindAnyProperty(type, property) is null && NameTheBase(gen, type, holder is null ? [] : [holder]) is { Length: > 0 } hint)
			gen.Report(UnknownPropertyOfView, at, type.ToDisplayString(), property, hint);
		else
			gen.Report(UnknownProperty, at, type.ToDisplayString(), property);
	}

	// The static Set<Prop>(target, value) an attached property `Owner.Prop` is set through, with the owner resolved in XML
	// namespace `ns`; null when either does not resolve, with `owner` null when the type itself is unknown.
	private static IMethodSymbol? FindAttachedSetter(Gen gen, XNamespace ns, string ownerName, string property, out INamedTypeSymbol? owner)
	{
		owner = property.Length > 0 ? ResolveType(gen.Compilation, ns, ownerName) : null;
		return owner is null ? null : AttachedSetter(gen, owner, property);
	}

	// Report each attribute of `el` that isn't one of `taken`, where `el` is markup the generator reads rather than an object
	// it builds: a Style, a style's Setter, a ResourceDictionary, a property element. An x: directive there means nothing
	// either, and is an error but for those that IsDirective ignores, as an attribute in a foreign namespace is: x:Uid, and
	// an x:Key, an x:Name or an x:FieldModifier on a Setter or a ResourceDictionary. WinUI takes no name on a property
	// element, and takes a Style's for its key. `takes` tells the reader what `el` does take.
	private static void ReportOtherAttributes(Gen gen, XElement el, string takes, params XName[] taken)
	{
		var mayBeNamed = el.Name.LocalName is "Setter" or "ResourceDictionary";
		foreach (var attr in el.Attributes())
		{
			var ns = attr.Name.Namespace;
			var local = attr.Name.LocalName;
			if (attr.IsNamespaceDeclaration || IsIgnorable(el, ns) || taken.Contains(attr.Name))
				continue;
			if (ns == X && (local == "Uid" || mayBeNamed && local is "Name" or "Key" or "FieldModifier"))
				IsDirective(gen, el, attr);
			else if (ns != X && ns != XNamespace.None && ns != ExtensionNs && !local.Contains('.'))
				gen.Report(IgnoredContent, attr, $"attribute '{local}' in XML namespace '{ns.NamespaceName}'");
			else if (ns == X || el.Name.LocalName.Contains('.'))
				gen.Report(OutsideSubset, attr, $"'{(ns == X ? "x:" : "")}{local}' on <{el.Name.LocalName}>", takes);
			else
				gen.Report(UnknownProperty, attr, el.Name.LocalName, local);
		}
	}

	// Report every attribute on a property element (<Owner.Prop>) below `el`, whatever reads that element: as in WinUI it
	// takes none, since it is only the property's value.
	private static void ReportPropertyElementAttributes(Gen gen, XElement el)
	{
		foreach (var child in el.Elements())
		{
			if (IsIgnorable(child, child.Name.Namespace))
				continue;
			if (child.Name.LocalName.Contains('.'))
				ReportOtherAttributes(gen, child, " (a property element takes no attributes, only the property's value inside it)");
			ReportPropertyElementAttributes(gen, child);
		}
	}

	// Report the text in `el`, where `el` holds only elements, or nothing: WinUI's XAML compiler refuses text there too. `takes`
	// tells the reader what it does take. Whether there was any is the result.
	private static bool ReportText(Gen gen, XElement el, string takes)
	{
		if (el.Nodes().OfType<XText>().FirstOrDefault(static t => !string.IsNullOrWhiteSpace(t.Value)) is not { } text)
			return false;
		gen.Report(OutsideSubset, text, $"Text in <{el.Name.LocalName}>", $" ({takes})");
		return true;
	}

	// Note in `given`, which holds what an object's markup has set so far, that `at` sets `property`: a property of the
	// object, or the setter of an attached one. A property set already is reported, since this value would quietly replace
	// the first.
	private static void ReportIfGiven(Gen gen, HashSet<ISymbol> given, XObject at, INamedTypeSymbol type, ISymbol property)
	{
		if (!given.Add(property))
			ReportTwice(gen, at, property is IMethodSymbol setter ? $"{setter.ContainingType.Name}.{setter.Name.Substring("Set".Length)}" : $"{type.Name}.{property.Name}");
	}

	private static void ReportTwice(Gen gen, XObject at, string property) =>
		gen.Report(OutsideSubset, at, $"Setting {property} twice", " (set it once, as an attribute, a property element or content)");

	private static bool TryValidateName(Gen gen, Scope scope, XAttribute? nameAttr)
	{
		if (nameAttr is null)
			return false;
		var name = nameAttr.Value;
		// The name becomes a field (page) or a local (template); both must be a unique, non-reserved C# identifier
		// within their scope. The page scope's set is the generator's global set (also seeded with the reserved Root).
		if (IsValidFieldIdentifier(name) && scope.Names.Add(name))
			return true;
		gen.Report(InvalidName, nameAttr, name);
		return false;
	}

	private static bool IsValidFieldIdentifier(string name) =>
		SyntaxFacts.IsValidIdentifier(name) && SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None;

	private static string NewName(Gen gen, string prefix)
	{
		string name;
		do name = $"{prefix}{gen.Counter++}"; while (!gen.UsedNames.Add(name));
		return name;
	}

	private static (string? ns, string cls) SplitClass(string full)
	{
		var dot = full.LastIndexOf('.');
		return dot < 0 ? (null, full) : (full.Substring(0, dot), full.Substring(dot + 1));
	}

	private static string MakeHintName(string fullClass, string suffix)
	{
		var sb = new StringBuilder(fullClass.Length + suffix.Length + 5);
		foreach (var c in fullClass)
			sb.Append(char.IsLetterOrDigit(c) || c == '.' || c == '_' ? c : '_');
		return sb.Append(suffix).Append(".g.cs").ToString();
	}

	private static DiagnosticInfo MakeDiagnostic(DiagnosticDescriptor descriptor, string path, SourceText text, XObject node, string[] args)
	{
		var li = (IXmlLineInfo)node;
		if (!li.HasLineInfo())
			return MakeDiagnostic(descriptor, path, text, 1, 1, args);
		var (line, col) = (li.LineNumber, li.LinePosition);
		// A text run starts straight after the tag before it, white space included, which may be lines above what it says.
		// The source is what is read past, since a line break written as &#10; is no new line there.
		if (node is XText)
		{
			var at = text.Lines[line - 1].Start + col - 1;
			while (at < text.Length && char.IsWhiteSpace(text[at]))
				at++;
			var said = text.Lines.GetLinePosition(at);
			(line, col) = (said.Line + 1, said.Character + 1);
		}
		return MakeDiagnostic(descriptor, path, text, line, col, NodeLength(node), args);
	}

	private static DiagnosticInfo MakeDiagnostic(DiagnosticDescriptor descriptor, string path, SourceText text, int line, int col, string[] args) =>
		MakeDiagnostic(descriptor, path, text, line, col, 0, args);

	// Build a diagnostic whose span covers <paramref name="length"/> characters of the offending token starting at
	// (line, col). A length of 0 (a parse error, or a node with no line info) degenerates to a caret at the start.
	private static DiagnosticInfo MakeDiagnostic(DiagnosticDescriptor descriptor, string path, SourceText text, int line, int col, int length, string[] args)
	{
		var startLp = new LinePosition(Math.Max(0, line - 1), Math.Max(0, col - 1));
		var start = 0;
		if (startLp.Line < text.Lines.Count)
			start = Math.Min(text.Lines[startLp.Line].Start + startLp.Character, text.Length);
		var end = Math.Min(start + Math.Max(0, length), text.Length);
		var span = TextSpan.FromBounds(start, end);
		return new DiagnosticInfo(descriptor, path, span, text.Lines.GetLinePositionSpan(span), args);
	}

	// The character width of a node's offending token, so the squiggle covers it rather than collapsing to a caret:
	// an attribute spans its whole `name="value"` form, a text run the first line of what it says, and an element its
	// (possibly prefixed) tag name — the token the line info points at.
	private static int NodeLength(XObject node) => node switch
	{
		XAttribute attr => attr.ToString().Length,
		XText t => t.Value.Trim().Split('\n')[0].TrimEnd().Length,
		XElement el => el.Name.LocalName.Length + (el.GetPrefixOfNamespace(el.Name.Namespace) is { Length: > 0 } p ? p.Length + 1 : 0),
		_ => 0,
	};

	private static readonly SymbolDisplayFormat SurfaceFormat = new(
		globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
		typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
		genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters | SymbolDisplayGenericsOptions.IncludeTypeConstraints,
		memberOptions: SymbolDisplayMemberOptions.IncludeAccessibility | SymbolDisplayMemberOptions.IncludeModifiers
			| SymbolDisplayMemberOptions.IncludeType | SymbolDisplayMemberOptions.IncludeParameters | SymbolDisplayMemberOptions.IncludeRef,
		parameterOptions: SymbolDisplayParameterOptions.IncludeType | SymbolDisplayParameterOptions.IncludeParamsRefOut,
		propertyStyle: SymbolDisplayPropertyStyle.ShowReadWriteDescriptor,
		miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

	// Fingerprint of the type surface the generator depends on: each type's non-private members with their full
	// signatures, so a changed property type or a new overload invalidates the cache as surely as a new member does.
	// Excludes method bodies and private members, so a body-only edit re-emits nothing.
	private static string ComputeFingerprint(Compilation c, CancellationToken ct)
	{
		var sb = new StringBuilder();

		// Current assembly: page classes, ViewModels, code-behind and extension types — public or internal, since the
		// generated partial reaches both. Changes here affect {x:Bind} path resolution, event-handler signature checks
		// and the types markup names.
		foreach (var type in GetVisibleTypes(c.Assembly.GlobalNamespace, includeInternal: true, ct).OrderBy(static t => t.ToDisplayString(), StringComparer.Ordinal))
			AppendSurface(sb, type, ct);

		// Vysara assemblies: control types and their properties, used by ResolveType + FindProperty.
		foreach (var type in GetVysaraTypes(c, ct).OrderBy(static t => t.ToDisplayString(), StringComparer.Ordinal))
			AppendSurface(sb, type, ct);

		return sb.ToString();
	}

	// Fingerprint of a view's own private members, with their signatures: its generated code is nested in it and reaches
	// them (a path may read a private property, and a function may call a private method), so renaming one runs the
	// generator for that view's markup again, which reports what no longer resolves instead of leaving generated code that
	// no longer compiles. The shared fingerprint leaves private members out, so an edit to one re-runs only its own view.
	private static string ComputeViewFingerprint(Compilation c, string xaml, CancellationToken ct)
	{
		ct.ThrowIfCancellationRequested();
		if (XClassAttribute.Match(xaml) is not { Success: true } match || c.GetTypeByMetadataName(match.Groups[1].Value) is not { } view)
			return "";
		return string.Join(";", view.GetMembers()
			.Where(static m => m.DeclaredAccessibility == Accessibility.Private && !m.IsImplicitlyDeclared)
			.Select(static m => m.ToDisplayString(SurfaceFormat))
			.OrderBy(static s => s, StringComparer.Ordinal));
	}

	// A root element's x:Class, through whatever prefix the markup gives XAML's namespace.
	private static readonly Regex XClassAttribute = new(@"\b[\w.-]+:Class\s*=\s*[""']([^""']+)[""']", RegexOptions.CultureInvariant);

	// One type's surface: its shape (base, interfaces, abstract/static, sealed, which a view's root and base turn on, and
	// partial, which a view is), then each non-private member with its accessibility, type, parameters and accessors. A property
	// that gains a setter, changes type or becomes internal changes the generated code, so each of those changes the fingerprint.
	private static void AppendSurface(StringBuilder sb, INamedTypeSymbol type, CancellationToken ct)
	{
		ct.ThrowIfCancellationRequested();
		sb.Append(type.ToDisplayString(SurfaceFormat)).Append(':').Append(type.BaseType?.ToDisplayString(SurfaceFormat));
		foreach (var iface in type.AllInterfaces.Select(static i => i.ToDisplayString(SurfaceFormat)).OrderBy(static s => s, StringComparer.Ordinal))
			sb.Append(',').Append(iface);
		sb.Append(type.IsAbstract ? " abstract" : "").Append(type.IsStatic ? " static" : "").Append(type.IsSealed ? " sealed" : "")
			.Append(IsPartial(type, ct) ? " partial" : "").Append('{');
		foreach (var member in type.GetMembers()
			.Where(static m => m.DeclaredAccessibility is not (Accessibility.Private or Accessibility.NotApplicable))
			.Select(static m => m.ToDisplayString(SurfaceFormat))
			.OrderBy(static s => s, StringComparer.Ordinal))
			sb.Append(member).Append(';');
		sb.AppendLine("}");
	}

	private static IEnumerable<INamedTypeSymbol> GetVisibleTypes(INamespaceOrTypeSymbol root, bool includeInternal, CancellationToken ct)
	{
		ct.ThrowIfCancellationRequested();
		if (root is INamedTypeSymbol ts && (ts.DeclaredAccessibility == Accessibility.Public || (includeInternal && ts.DeclaredAccessibility == Accessibility.Internal)))
			yield return ts;
		foreach (var member in root.GetMembers())
		{
			if (member is INamespaceOrTypeSymbol child)
			{
				foreach (var t in GetVisibleTypes(child, includeInternal, ct))
					yield return t;
			}
		}
	}

	private static IEnumerable<INamedTypeSymbol> GetVysaraTypes(Compilation c, CancellationToken ct)
	{
		foreach (var module in c.Assembly.Modules)
			foreach (var asm in module.ReferencedAssemblySymbols)
			{
				if (!asm.Name.StartsWith("BinaryVibrance.Vysara", StringComparison.Ordinal)) continue;
				foreach (var t in GetVisibleTypes(asm.GlobalNamespace, includeInternal: false, ct))
					yield return t;
			}
	}
}
