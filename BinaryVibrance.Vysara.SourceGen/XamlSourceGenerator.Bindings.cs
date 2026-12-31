using System.Text;
using System.Xml.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace BinaryVibrance.Vysara.SourceGen;

partial class XamlSourceGenerator
{
	private const string Visible = "global::BinaryVibrance.Vysara.Visibility.Visible";
	private const string Collapsed = "global::BinaryVibrance.Vysara.Visibility.Collapsed";

	// One {x:Bind} on `prop` of the element `targetVar` (of `targetType`), or one {vysara:RootBind}: resolved against its
	// root (the page, a DataTemplate's item, or a ControlTemplate's templated control; a RootBind's is the view's root
	// wherever it is), checked each way it flows, then handed on. On the page it joins the page's bindings, which the
	// page's Bindings helper reads as the view first joins a live tree, as WinUI's do; in a template a OneTime one is
	// assigned in the factory, and a OneWay or TwoWay one in a DataTemplate, or a RootBind there, is tracked by the
	// template's own helper, one per realized element. A OneWay one follows INotifyPropertyChanged along its paths, and
	// the dependency properties of the elements they pass through.
	private static void EmitXBind(Gen gen, Scope scope, XAttribute attr, string targetVar, INamedTypeSymbol targetType, BindTarget prop, XBindSpec spec)
	{
		if (spec.FromRoot && scope.PageExpr is null)
		{
			if (attr.Parent?.Ancestors().FirstOrDefault(static a => a.Name.LocalName is "ControlTemplate" or "ItemsPanelTemplate")?.Name.LocalName == "ItemsPanelTemplate")
				gen.Report(OutsideSubset, attr, "{vysara:RootBind} in an ItemsPanelTemplate",
					" (an ItemsPanelTemplate builds its panel with no view's root to start at; give the panel its values directly)");
			else
				gen.Report(OutsideSubset, attr, "{vysara:RootBind} in a ControlTemplate",
					" (a ControlTemplate is shared by every control it is applied to, and has no view's root to start at; follow the templated control with {TemplateBinding} or {x:Bind})");
			return;
		}

		// FallbackValue / TargetNullValue are values of the property, converted like any other.
		var fallbackCode = spec.Fallback is null ? null : ConvertOrReport(gen, attr, prop.Type, spec.Fallback, $"{prop.Name} FallbackValue", prop.Member);
		var targetNullCode = spec.TargetNull is null ? null : ConvertOrReport(gen, attr, prop.Type, spec.TargetNull, $"{prop.Name} TargetNullValue", prop.Member);
		if ((spec.Fallback is not null && fallbackCode is null) || (spec.TargetNull is not null && targetNullCode is null))
			return;

		if (scope.IsControlTemplate && spec.OneWay)
		{
			gen.Report(OutsideSubset, attr, $"Mode={(spec.TwoWay ? "TwoWay" : "OneWay")} on an {{x:Bind}} in a ControlTemplate",
				" (a ControlTemplate's {x:Bind} is read once, against the templated control; follow one of its properties with {TemplateBinding})");
			return;
		}
		if (prop.AttachedSetter is not null && spec.TwoWay)
		{
			gen.Report(TwoWayNoWriteBack, attr, prop.Name, "an attached property has no change event to write back from; bind it OneWay");
			return;
		}

		// The root a path starts from, and the expression that reaches it where the binding is first assigned. A RootBind
		// starts at the view's root even in a DataTemplate, which reaches it through the page its factory was given. A path
		// from the view's root may start at one of the view's named elements, as WinUI's x:Bind on a page does.
		var fromItem = scope.IsTemplate && !spec.FromRoot;
		var fromPage = scope.IsTemplate && spec.FromRoot;
		var rootType = fromItem ? scope.DataRootType : gen.PageType;
		var rootName = fromItem ? "the template data type (set x:DataType)" : gen.PageType?.ToDisplayString() ?? "the page";
		var rootExpr = !scope.IsTemplate ? "this" : scope.IsControlTemplate || scope.DataRootType is not null ? scope.DataRootExpr : "__item";

		var bind = spec.Function is not null
			? ResolveFunctionBind(gen, attr, targetVar, targetType, prop, spec, rootType, rootName, fromPage, atView: !fromItem)
			: ResolvePathBind(gen, scope, attr, targetVar, targetType, prop, spec, rootType, rootName, fromPage, atView: !fromItem);
		if (bind is null)
			return;
		if (bind.OneWay && !bind.Tracked.All(path => FollowDependencyProperties(gen, attr, bind, path, rootType)))
			return;
		bind.FallbackValue = fallbackCode;
		bind.TargetNullValue = targetNullCode;
		if (scope.IsControlTemplate)
			ResolveTemplateRung(gen, attr, targetType, prop, bind);
		AddBind(gen, scope, attr, targetVar, targetType, prop.Member, bind, rootExpr);
	}

	// Where a resolved binding goes: on the page, among the page's bindings; in a template, assigned once in the factory
	// (OneTime), or tracked by the template's helper, one per element it builds (OneWay, TwoWay). A OneTime
	// {vysara:RootBind} goes to the helper too, which reads it when the element is built and again whenever it joins a live
	// tree without following it: a row built while the page is still being built (an items control given its items by a
	// {StaticResource}) finds the elements declared below it unset, and one built before the page's constructor has
	// finished finds what the constructor sets after InitializeComponent unset, and would keep what it found. `rootExpr`
	// reaches the template's root in the factory.
	private static void AddBind(Gen gen, Scope scope, XAttribute attr, string targetVar, INamedTypeSymbol targetType, ISymbol member, Bind bind, string rootExpr)
	{
		if (scope.IsTemplate && !bind.OneWay && !bind.Tracked.Any(static p => p.FromPage))
		{
			NoteCodeRuns(gen, scope, targetVar, member);
			scope.Emit(AssignStatement(bind, rootExpr, targetVar, scope.PageExpr));
		}
		else if (!ReportIfCopied(gen, attr, targetType))
			(scope.IsTemplate ? scope.TemplateBindings : gen.Bindings).Add(bind);
	}

	// A struct is copied into what holds it as the tree is built (a TextRange into its highlighter's Ranges), so what a
	// binding sets on it any later is set on a copy that nothing reads. Returns whether `targetType` is one, reported.
	private static bool ReportIfCopied(Gen gen, XAttribute attr, INamedTypeSymbol targetType)
	{
		if (!targetType.IsValueType)
			return false;
		gen.Report(OutsideSubset, attr, $"Binding {targetType.Name}.{attr.Name.LocalName} with {attr.Value.Trim()}",
			$" (a {targetType.Name} is a struct, copied into what holds it before the binding sets it, so the value would never be seen; write it in the markup, or set it in code)");
		return true;
	}

	// Fills in `path`'s DependencyProperties: for each member read from a DependencyObject that declares a dependency
	// property behind it, that property, which a OneWay binding follows through RegisterPropertyChangedCallback, as WinUI's
	// x:Bind does (an element raises no PropertyChanged for one). The first member is read from the binding's root
	// (`rootType`), or from the view's root where a template's path starts there; a static member has none.
	// What it can't follow it reports, and returns false, rather than read once what the binding says it follows: a
	// dependency property whose field the generated class can't reach, and a value read from an element (any
	// DependencyObject that raises no PropertyChanged but the view itself, whose code-behind calls Bindings.Update) through
	// a member that is no dependency property, such as ScrollViewer.VerticalOffset. WinUI's x:Bind reads those once without
	// a word. A member an element's path only reads through (ItemsControl.Items) is read once, as it never changes.
	private static bool FollowDependencyProperties(Gen gen, XAttribute attr, Bind bind, BindPath path, INamedTypeSymbol? rootType)
	{
		if (gen.Compilation.GetTypeByMetadataName("BinaryVibrance.Vysara.DependencyObject") is not { } dependencyObject)
			return true;
		var notifying = gen.Compilation.GetTypeByMetadataName("System.ComponentModel.INotifyPropertyChanged");
		var mode = bind.TwoWay ? "TwoWay" : "OneWay";
		var properties = new string?[path.Length];
		for (var i = 0; i < path.Length; i++)
		{
			var owner = i > 0 ? path.ResultTypes[i - 1] as INamedTypeSymbol
				: path.StaticOwner is not null ? null
				: path.FromPage ? gen.PageType : rootType;
			if (owner is null || !IsAssignableTo(owner, dependencyObject))
				continue;
			var segment = path.Segments[i];
			if (FindDependencyProperty(owner, segment) is { } field)
			{
				if (!gen.Compilation.IsSymbolAccessibleWithin(field, GeneratedClass(gen)) && !InheritedByView(gen, field))
				{
					gen.Report(OutsideSubset, attr, $"Following {owner.Name}.{segment} with Mode={mode}",
						$" (its dependency property's field {field.ContainingType.ToDisplayString()}.{field.Name} is {field.DeclaredAccessibility.ToString().ToLowerInvariant()}, so the view can't follow it; make the field internal or public, or read it once with Mode=OneTime)");
					return false;
				}
				properties[i] = $"{Fq(field.ContainingType)}.{field.Name}";
				continue;
			}
			var theView = i == 0 && SymbolEqualityComparer.Default.Equals(owner, gen.PageType);
			var notifies = notifying is not null && owner.AllInterfaces.Contains(notifying, SymbolEqualityComparer.Default);
			if (i == path.Length - 1 && !theView && !notifies)
			{
				gen.Report(OutsideSubset, attr, $"Following {owner.Name}.{segment}, which is no dependency property, with Mode={mode}",
					" (an element raises no PropertyChanged, so the binding would keep the first value it read; bind a dependency property, or read it once with Mode=OneTime)");
				return false;
			}
		}
		path.DependencyProperties = properties;
		return true;
	}

	// A path binding: the path read from the root, or the root itself where there is no path (a template's item, or a
	// RootBind's view). `fromPage`: the root is the view a template reaches through its page, not the template's item.
	// `atView`: the root is the view's, whose named elements the path may start at.
	private static Bind? ResolvePathBind(Gen gen, Scope scope, XAttribute attr, string targetVar, INamedTypeSymbol targetType, BindTarget prop,
		XBindSpec spec, INamedTypeSymbol? rootType, string rootName, bool fromPage, bool atView)
	{
		BindPath path;
		ITypeSymbol leafType;
		if (spec.Path.Length == 0)
		{
			if (!scope.IsTemplate && !spec.FromRoot)
			{
				gen.Report(BadXBind, attr, attr.Value.Trim(), "an {x:Bind} with no path binds a template's item; on a page, name a path");
				return null;
			}
			path = new BindPath([], []) { FromPage = fromPage };
			leafType = (ITypeSymbol?)rootType ?? gen.Compilation.ObjectType;
		}
		else
		{
			if (ResolveBindPath(gen, attr, rootType, rootName, spec.Path, atView, fromPage) is not { } resolved)
				return null;
			path = resolved;
			leafType = path.Leaf;
		}
		return PathBind(gen, attr, targetVar, targetType, prop, spec.OneWay, spec.TwoWay, path, leafType, rootType,
			spec.FromRoot ? "the view's root itself" : "a template's item itself");
	}

	// A path binding once its path is resolved, `leafType` being what it reads (the root's type where it has no path):
	// checked for the property it sets, and for TwoWay, for writing back to the path's leaf, a member of `rootType` where
	// the path is one member long. `itself` names what a path with no members reads, which has nothing to write back to.
	private static Bind? PathBind(Gen gen, XAttribute attr, string targetVar, INamedTypeSymbol targetType, BindTarget prop, bool oneWay, bool twoWay,
		BindPath path, ITypeSymbol leafType, INamedTypeSymbol? rootType, string itself)
	{
		if (!ForwardConversion(gen, attr, prop, leafType, out var toVisibility))
			return null;

		var bind = new Bind
		{
			TargetVar = targetVar,
			TargetProp = prop.Name,
			AttachedSetter = prop.AttachedSetter,
			TargetElementType = targetType,
			Path = path,
			LeafType = leafType,
			// The item itself is fixed for its element's life, so a binding to it is read once whatever its Mode.
			OneWay = oneWay && path.Length > 0,
			ToVisibility = toVisibility,
		};
		if (!twoWay)
			return bind;

		// TwoWay: the control's {Prop}Changed writes the value back to the path's leaf, converted for it. What can't be
		// written back is an error whether or not the control has the event; a control without one is read OneWay.
		var reason = path.Length == 0 ? $"{itself} has no path to write to"
			: toVisibility ? "a Visibility does not convert back to a bool"
			: WriteBackFormat(gen, prop.Type, leafType) is not { } format ? $"a {prop.Type.ToDisplayString()} does not convert to the source's {leafType.ToDisplayString()}"
			: !IsWritable(path.Length == 1 ? path.StaticOwner ?? rootType : path.ResultTypes[path.Length - 2], path.Segments[path.Length - 1]) ? $"'{path.Segments[path.Length - 1]}' has no setter"
			: null;
		if (reason is not null)
		{
			gen.Report(TwoWayNoWriteBack, attr, prop.Name, reason);
			return null;
		}
		if (FindEvent(targetType, prop.Name + "Changed") is null)
		{
			gen.Report(TwoWayNoEvent, attr, targetType.ToDisplayString(), prop.Name);
			return bind;
		}
		bind.TwoWay = true;
		bind.WriteBack = WriteBackFormat(gen, prop.Type, leafType)!;
		return bind;
	}

	// A function binding: a method called with the values of its argument paths, each read from the binding's root
	// (through a template's page where `fromPage`; from one of the view's named elements where `atView` and the path
	// starts there). As WinUI's function bindings name one, the method is named by a path from the root: one of the root's
	// own ({x:Bind Format(Level)}, the view's method on the view, the item's in a DataTemplate), or one of an object a path
	// reaches ({x:Bind ViewModel.Format(Level)}), an instance method or a static one; or it is a static method named
	// through its type's xmlns prefix ({x:Bind local:Format.Percent(Level)}). OneTime or OneWay, following the object it
	// is called on as well as its arguments; it has nothing to write a TwoWay value back to.
	private static Bind? ResolveFunctionBind(Gen gen, XAttribute attr, string targetVar, INamedTypeSymbol targetType, BindTarget prop,
		XBindSpec spec, INamedTypeSymbol? rootType, string rootName, bool fromPage, bool atView)
	{
		var function = spec.Function!;
		if (spec.TwoWay)
		{
			gen.Report(TwoWayNoWriteBack, attr, prop.Name, $"'{function}' is a function, with no path to write back to");
			return null;
		}
		var dot = function.LastIndexOf('.');
		var methodName = function.Substring(dot + 1);
		// Where the method is looked for, as a diagnostic names it, and for a method named by a path, what it is called on.
		string ownerName;
		List<IMethodSymbol> named;
		BindPath? receiver = null;
		if (function.IndexOf(':') >= 0)
		{
			var typeName = function.Substring(0, dot);
			if (ResolveTypeName(gen, attr.Parent!, typeName) is not { } type)
			{
				gen.Report(BadXBindFunction, attr, function, $"'{typeName}' names no type (a type is named through its xmlns prefix, as xmlns:local=\"using:App.Views\")");
				return null;
			}
			ownerName = type.ToDisplayString();
			named = type.GetMembers(methodName).OfType<IMethodSymbol>().Where(static m => m.MethodKind == MethodKind.Ordinary).ToList();
		}
		else
		{
			INamedTypeSymbol? owner;
			if (dot < 0)
			{
				receiver = new BindPath([], []) { FromPage = fromPage };
				owner = rootType;
				ownerName = rootType?.ToDisplayString() ?? rootName;
			}
			else
			{
				var receiverPath = new PathSpec(null, function.Substring(0, dot).Split('.'));
				if (ResolveBindPath(gen, attr, rootType, rootName, receiverPath, atView, fromPage) is not { } reached)
					return null;
				receiver = reached;
				owner = reached.Leaf as INamedTypeSymbol;
				ownerName = reached.Leaf.ToDisplayString();
			}
			named = owner is null ? [] : MethodsOf(owner, methodName, gen.Compilation.ObjectType);
		}

		var arguments = new BindPath[spec.Arguments.Count];
		for (var i = 0; i < arguments.Length; i++)
		{
			if (ResolveBindPath(gen, attr, rootType, rootName, spec.Arguments[i], atView, fromPage) is not { } argument)
				return null;
			arguments[i] = argument;
		}

		// A method named through a type's prefix has nothing to be called on, so it must be static.
		var callable = named.Where(m => m is { IsGenericMethod: false, ReturnsVoid: false } && (m.IsStatic || receiver is not null)
			&& m.Parameters.All(static p => p.RefKind == RefKind.None)
			&& gen.Compilation.IsSymbolAccessibleWithin(m, GeneratedClass(gen))).ToList();
		var applicable = callable.Where(m => m.Parameters.Length == arguments.Length
			&& m.Parameters.Select((p, i) => gen.Compilation.ClassifyConversion(arguments[i].Leaf, p.Type).IsImplicit).All(static ok => ok)).ToList();
		if (applicable.Count > 1)
		{
			// The overload taking every argument as it is, where there is exactly one.
			var exact = applicable.Where(m => m.Parameters.Select((p, i) => SymbolEqualityComparer.Default.Equals(arguments[i].Leaf, p.Type)).All(static same => same)).ToList();
			if (exact.Count == 1)
				applicable = exact;
		}
		var argumentTypes = string.Join(", ", arguments.Select(static a => a.Leaf.ToDisplayString()));
		if (applicable.Count != 1)
		{
			gen.Report(BadXBindFunction, attr, function,
				named.Count == 0 ? $"{ownerName} has no method '{methodName}'"
				: callable.Count == 0 ? $"'{methodName}' is not {(receiver is null ? "a static method" : "a method")} the view can call, taking its arguments by value and returning a value"
				: applicable.Count == 0 ? $"no overload of '{methodName}' takes ({argumentTypes})"
				: $"more than one overload of '{methodName}' takes ({argumentTypes})");
			return null;
		}
		var method = applicable[0];
		if (!ForwardConversion(gen, attr, prop, method.ReturnType, out var toVisibility))
			return null;

		return new Bind
		{
			TargetVar = targetVar,
			TargetProp = prop.Name,
			AttachedSetter = prop.AttachedSetter,
			TargetElementType = targetType,
			Function = method,
			// A static method is called through its type, whatever path named it.
			FunctionReceiver = method.IsStatic ? null : receiver,
			Arguments = arguments,
			LeafType = method.ReturnType,
			OneWay = spec.OneWay,
			ToVisibility = toVisibility,
		};
	}

	// The ordinary methods named `name` that a value of `type` has: its own and its bases' (an interface's own, those of
	// the interfaces it extends, then `objectType`'s, which every value it holds has too), a base's left out where a type
	// nearer `type` declares one taking the same parameters, which overrides or hides it, so calling either is one call.
	private static List<IMethodSymbol> MethodsOf(INamedTypeSymbol type, string name, INamedTypeSymbol objectType)
	{
		var methods = new List<IMethodSymbol>();
		IEnumerable<INamedTypeSymbol> types = type.TypeKind == TypeKind.Interface ? [type, .. type.AllInterfaces, objectType] : Bases(type);
		foreach (var t in types)
		{
			foreach (var method in t.GetMembers(name).OfType<IMethodSymbol>())
			{
				if (method.MethodKind == MethodKind.Ordinary && !methods.Any(known => SameParameters(known, method)))
					methods.Add(method);
			}
		}
		return methods;

		static IEnumerable<INamedTypeSymbol> Bases(INamedTypeSymbol type)
		{
			for (INamedTypeSymbol? t = type; t is not null; t = t.BaseType)
				yield return t;
		}

		static bool SameParameters(IMethodSymbol a, IMethodSymbol b) =>
			a.Parameters.Length == b.Parameters.Length
			&& a.Parameters.Zip(b.Parameters, static (p, q) => SymbolEqualityComparer.Default.Equals(p.Type, q.Type)).All(static same => same);
	}

	// A binding's path, or a function's argument path, resolved: read from the binding's root (`rootType`, named `rootName`
	// in a diagnostic), or, as WinUI's x:Bind takes it, from a static property or field of the type its xmlns prefix names
	// (local:Settings.Current.Name), which needs no root, so it reads the same on a page and in any template. The members
	// after the first are read from what it holds, as a root's are. A path from the view's root (`atView`: an {x:Bind} on
	// the view, or a {vysara:RootBind} anywhere) may also start at a named element of the view, whose field the view's
	// generated class declares, as WinUI's x:Bind on a page may; `fromPage`, a template reaches its root through the page
	// its factory was given. Reports and returns null where it does not resolve.
	private static BindPath? ResolveBindPath(Gen gen, XAttribute attr, INamedTypeSymbol? rootType, string rootName, PathSpec spec,
		bool atView = false, bool fromPage = false)
	{
		if (spec.Owner is null)
		{
			if (TryResolvePath(rootType, spec.Segments, out var resultTypes, out _))
				return new BindPath(spec.Segments, resultTypes) { FromPage = fromPage };
			ITypeSymbol[] after = [];
			if (atView && gen.PageNames.TryGetValue(spec.Segments[0], out var element)
				&& (spec.Length == 1 || TryResolvePath(element, spec.Segments.Skip(1).ToArray(), out after, out _)))
				return new BindPath(spec.Segments, [element, .. after]) { FromPage = fromPage };
			gen.Report(BindPathUnresolved, attr, spec.ToString(), rootName);
			return null;
		}

		if (ResolveTypeName(gen, attr.Parent!, spec.Owner) is not { } owner)
		{
			gen.Report(BadXBind, attr, attr.Value.Trim(), $"'{spec.Owner}' names no type (a type is named through its xmlns prefix, as xmlns:local=\"using:App.Views\")");
			return null;
		}
		var first = spec.Segments[0];
		if (FindStaticReadable(owner, first) is not ({ } member, { } firstType))
		{
			if (FindReadable(owner, first) is not null)
				gen.Report(BadXBind, attr, attr.Value.Trim(), $"'{first}' is not a static member of {owner.ToDisplayString()} (a path through a type's xmlns prefix starts at a static property or field)");
			else
				gen.Report(BindPathUnresolved, attr, spec.ToString(), owner.ToDisplayString());
			return null;
		}
		if (!gen.Compilation.IsSymbolAccessibleWithin(member, GeneratedClass(gen)))
		{
			gen.Report(BadXBind, attr, attr.Value.Trim(), $"{owner.ToDisplayString()}.{first} is not one the view can read");
			return null;
		}
		ITypeSymbol[] rest = [];
		if (spec.Length > 1 && (firstType is not INamedTypeSymbol held || !TryResolvePath(held, spec.Segments.Skip(1).ToArray(), out rest, out _)))
		{
			gen.Report(BindPathUnresolved, attr, spec.ToString(), owner.ToDisplayString());
			return null;
		}
		return new BindPath(spec.Segments, [firstType, .. rest]) { StaticOwner = owner };
	}

	// `owner`'s static property with a getter, or static field (a constant among them), named `name`, declared on it or a
	// base: what is read (the getter, or the field) and the type it reads; null where there is none.
	private static (ISymbol Read, ITypeSymbol Type)? FindStaticReadable(INamedTypeSymbol owner, string name)
	{
		for (INamedTypeSymbol? t = owner; t is not null; t = t.BaseType)
		{
			foreach (var member in t.GetMembers(name))
			{
				switch (member)
				{
					case IPropertySymbol { IsStatic: true, IsIndexer: false, GetMethod: { } getter } property:
						return (getter, property.Type);
					case IFieldSymbol { IsStatic: true } field:
						return (field, field.Type);
				}
			}
		}
		return null;
	}

	// Whether a value of `source` reaches the property: as it is, or a bool shown as a Visibility, as WinUI's x:Bind
	// converts it (true Visible, false Collapsed).
	private static bool ForwardConversion(Gen gen, XAttribute attr, BindTarget prop, ITypeSymbol source, out bool toVisibility)
	{
		toVisibility = false;
		if (gen.Compilation.ClassifyConversion(source, prop.Type).IsImplicit)
			return true;
		if (prop.Type.ToDisplayString() == "BinaryVibrance.Vysara.Visibility" && IsBool(source))
		{
			toVisibility = true;
			return true;
		}
		gen.Report(BindTypeMismatch, attr, source.ToDisplayString(), prop.Name, prop.Type.ToDisplayString());
		return false;
	}

	private static bool IsBool(ITypeSymbol type) =>
		type.SpecialType == SpecialType.System_Boolean || (NullableUnderlying(type) is { SpecialType: SpecialType.System_Boolean });

	private static ITypeSymbol? NullableUnderlying(ITypeSymbol type) =>
		type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : null;

	// How a TwoWay write-back turns the control's value (`{0}`) into the source's type, or null where it can't: as it is
	// where that converts implicitly, a nullable control value (a ToggleButton's bool?) taken as its value or the default,
	// and a number cast to the source's numeric type (a Slider's double into a float).
	private static string? WriteBackFormat(Gen gen, ITypeSymbol control, ITypeSymbol source)
	{
		var compilation = gen.Compilation;
		if (compilation.ClassifyConversion(control, source).IsImplicit)
			return "{0}";
		if (NullableUnderlying(control) is { } underlying)
		{
			var fromValue = compilation.ClassifyConversion(underlying, source);
			if (fromValue.IsImplicit)
				return "({0}).GetValueOrDefault()";
			if (fromValue is { IsExplicit: true, IsNumeric: true })
				return $"({Fq(source)})({{0}}).GetValueOrDefault()";
		}
		return compilation.ClassifyConversion(control, source) is { IsExplicit: true, IsNumeric: true } ? $"({Fq(source)})({{0}})" : null;
	}

	// Whether `owner` has a settable property or a writable field named `name`, which a TwoWay write-back assigns.
	private static bool IsWritable(ITypeSymbol? owner, string name)
	{
		for (var t = owner as INamedTypeSymbol; t is not null; t = t.BaseType)
		{
			foreach (var member in t.GetMembers(name))
			{
				switch (member)
				{
					case IPropertySymbol property:
						return property.SetMethod is { IsInitOnly: false };
					case IFieldSymbol field:
						return !field.IsReadOnly && !field.IsConst;
				}
			}
		}
		return false;
	}

	// --- The code that pushes a binding's value ---

	// The statement that pushes the binding's value, read from `root` (or from `page`, for a template's path from the page),
	// into `target`'s property: an expression statement, or a block where it needs locals of its own, so statements side by
	// side never share one.
	private static string AssignStatement(Bind b, string root, string target, string? page = null)
	{
		if (b.Function is { } function)
			return FunctionStatement(b, function, root, target, page);

		var read = PathRead(root, b.Path!, b.Path!.Length, page);
		if (!b.ToVisibility)
			return Set(b, target, CoalesceRead(read, b.LeafType, b.FallbackValue, b.TargetNullValue));
		if (!read.Contains("?.") && NullableUnderlying(b.LeafType) is null)
			return Set(b, target, $"({read}) ? {Visible} : {Collapsed}");
		var whenNull = b.TargetNullValue ?? b.FallbackValue;
		return whenNull is null
			? Set(b, target, $"({read}) == true ? {Visible} : {Collapsed}")
			: $"{{ var __v = {read}; {Set(b, target, $"__v is null ? ({whenNull}) : (__v == true ? {Visible} : {Collapsed})")} }}";
	}

	// The statement that gives `target` the binding's value: its property assigned, or an attached property's owner's
	// Set<Prop>(target, value) called.
	private static string Set(Bind b, string target, string value) =>
		b.TemplateDp is { } dp ? $"global::BinaryVibrance.Vysara.Generated.TemplateValues.Set({target}, {dp}, {(b.TemplateCast is { } cast ? $"({cast})({value})" : value)});"
		: b.AttachedSetter is { } setter ? $"{setter}({target}, {value});"
		: $"{target}.{b.TargetProp} = {value};";

	// A ControlTemplate's {x:Bind} gives its part a value as the template's other values do: on the part's Template rung,
	// through the dependency property behind the property (an attached one's owner's), converted where its type differs
	// implicitly. A plain CLR property with no dependency property has no levels and is set through its setter; any other
	// value that can't reach the Template rung is set as the part's own and reported (VYSARA027), as a plain value is.
	private static void ResolveTemplateRung(Gen gen, XAttribute attr, INamedTypeSymbol targetType, BindTarget prop, Bind bind)
	{
		// An attached property's name is Owner.Prop in the markup; its dependency property is named after its setter's Set<Prop>
		var (owner, name) = prop.AttachedSetter is not null && prop.Member is IMethodSymbol setter
			? (setter.ContainingType, setter.Name.Substring("Set".Length))
			: (targetType, prop.Name);
		var found = FindDependencyProperty(owner, name);
		if (found is null && prop.AttachedSetter is null)
			return;
		if (found is { } dp && DependencyValueType(dp) is { } valueType)
		{
			if (SymbolEqualityComparer.Default.Equals(valueType, prop.Type))
			{
				bind.TemplateDp = $"{Fq(dp.ContainingType!)}.{dp.Name}";
				return;
			}
			if (prop.AttachedSetter is null && gen.Compilation.ClassifyConversion(prop.Type, valueType).IsImplicit)
			{
				bind.TemplateDp = $"{Fq(dp.ContainingType!)}.{dp.Name}";
				bind.TemplateCast = Fq(valueType);
				return;
			}
		}
		gen.Report(TemplateValueOnLocal, attr, $"{owner.Name}.{name}",
			found is null ? $"{owner.Name} declares no dependency property {name}Property" : $"its value's type, {prop.Type.ToDisplayString()}, does not convert implicitly to its dependency property's");
	}

	// A function binding's push: each argument read from `root`, and the method called on what its receiver path reads (the
	// root itself where it is the root's method), or through its type where it is static; where an argument's path, or
	// the receiver's, passes through an object that may be null, the call waits for it, and the target takes the
	// FallbackValue meanwhile (or keeps what it shows), as WinUI's x:Bind does.
	private static string FunctionStatement(Bind b, IMethodSymbol function, string root, string target, string? page)
	{
		var checks = new List<string>();
		string callee;
		if (b.FunctionReceiver is not { } receiver)
			callee = Fq(function.ContainingType);
		else if (receiver.Length == 0)
			callee = receiver.Root(root, page);
		else
		{
			callee = PathRead(root, receiver, receiver.Length, page);
			if (callee.Contains("?.") || receiver.Leaf.IsReferenceType)
			{
				checks.Add($"{callee} is {{ }} __f");
				callee = "__f";
			}
		}
		var args = new List<string>();
		for (var k = 0; k < b.Arguments.Length; k++)
		{
			var arg = b.Arguments[k];
			if (arg.Length == 1)
			{
				args.Add($"{arg.Root(root, page)}.{arg.Segments[0]}");
				continue;
			}
			var owner = PathRead(root, arg, arg.Length - 1, page);
			if (owner.Contains("?.") || arg.ResultTypes[arg.Length - 2].IsReferenceType)
			{
				checks.Add($"{owner} is {{ }} __a{k}");
				args.Add($"__a{k}.{arg.Segments[arg.Length - 1]}");
			}
			else
				args.Add($"{owner}.{arg.Segments[arg.Length - 1]}");
		}
		var call = $"{callee}.{function.Name}({string.Join(", ", args)})";
		var returnsNullable = function.ReturnType.IsReferenceType || NullableUnderlying(function.ReturnType) is not null;
		var value = b.ToVisibility
			? NullableUnderlying(function.ReturnType) is null ? $"({call}) ? {Visible} : {Collapsed}" : $"({call}) == true ? {Visible} : {Collapsed}"
			: CoalesceRead(call, function.ReturnType, null, returnsNullable ? b.TargetNullValue : null);
		var assign = Set(b, target, value);
		if (checks.Count == 0)
			return assign;
		var otherwise = b.FallbackValue is null ? "" : $" else {Set(b, target, b.FallbackValue)}";
		return $"{{ if ({string.Join(" && ", checks)}) {assign}{otherwise} }}";
	}

	// The first `count` segments of `path` read from `root`, or from the path's static owner where it starts at one, or
	// from `page` where it starts at the page, each reference-typed member read null-conditionally so a null anywhere up
	// the chain yields null rather than throwing.
	private static string PathRead(string root, BindPath path, int count, string? page = null)
	{
		var sb = new StringBuilder(path.Root(root, page));
		for (var i = 0; i < count; i++)
			sb.Append(i == 0 || !path.ResultTypes[i - 1].IsReferenceType ? "." : "?.").Append(path.Segments[i]);
		return sb.ToString();
	}

	// The control→source assignment for a TwoWay reverse wire: the control's value converted for the source, assigned to
	// the path's leaf. Where the leaf's owner is reference-typed the chain to it is read null-conditionally and the write
	// guarded (a null intermediate is no write rather than an NRE); a value-typed owner is assigned in place, since writing
	// a copy would not reach the source.
	private static string WriteBack(Bind b, string controlValue, string? page)
	{
		var path = b.Path!;
		var rhs = b.WriteBack.Replace("{0}", controlValue);
		var leaf = path.Segments[path.Length - 1];
		if (path.Length > 1 && path.ResultTypes[path.Length - 2].IsReferenceType)
			return $"if ({PathRead("_root", path, path.Length - 1, page)} is {{ }} __o) __o.{leaf} = {rhs};";
		var sb = new StringBuilder(path.Root("_root", page));
		foreach (var segment in path.Segments)
			sb.Append('.').Append(segment);
		return $"{sb} = {rhs};";
	}

	// --- The binding helpers: the page's _Bindings, and a DataTemplate's, one per realized element ---

	private static GeneratedSource EmitBindings(string fullClass, string? ns, string cls, List<Bind> binds)
	{
		var sb = new StringBuilder();
		sb.AppendLine("// <auto-generated/> by BinaryVibrance.Vysara.SourceGen");
		sb.AppendLine("#nullable enable");
		if (ns is not null)
			sb.AppendLine($"namespace {ns};");
		sb.AppendLine();
		// The helper is nested in the view's class, so it reaches a named element's field whatever x:FieldModifier gave it.
		sb.AppendLine($"partial class {cls}");
		sb.AppendLine("{");
		sb.Append(BindingsClass($"{cls}_Bindings", cls, binds, template: false, "\t"));
		sb.AppendLine("}");
		return new GeneratedSource(MakeHintName(fullClass, ".Bindings"), sb.ToString());
	}

	// Where a binding's target is reached from inside its helper: the page's field (or the page itself, for a binding on an
	// unsealed root), or the template helper's own field for the element.
	private static string HelperTarget(Bind b, bool template) =>
		template ? $"_e_{b.TargetVar}" : b.TargetVar == "this" ? "_root" : $"_root.{b.TargetVar}";

	// Whether the member at `depth` along `path` is followed through its dependency property (RegisterPropertyChangedCallback)
	// rather than by INotifyPropertyChanged.
	private static bool IsFollowedProperty(BindPath path, int depth) =>
		depth < path.DependencyProperties.Length && path.DependencyProperties[depth] is not null;

	// The helper's field keeping a property callback's delegate: OnPathChanged's is _onPathChanged.
	private static string CallbackField(string callback) => $"_{char.ToLowerInvariant(callback[0])}{callback.Substring(1)}";

	// A binding helper class, at `indent`. It pushes each binding's value, wires each TwoWay binding's control back to its
	// source, and follows every OneWay path: INotifyPropertyChanged on each object along it, and the dependency property
	// behind each member read from an element (RegisterPropertyChangedCallback), so a change to a leaf updates the
	// bindings reading it and a change to an intermediate rewires and refreshes them all.
	// The page's (`template` false) is WinUI's Bindings: nothing is read until Initialize, which the view's root calls as
	// it first joins a live tree (Loading); Update reads every binding again, OneTime ones included, and follows the paths
	// again; StopTracking stops following them until the next Initialize or Update. A TwoWay control writes back only once
	// the bindings have been read, so the value it is built with never reaches the source.
	// A template's (`template`) pushes its values as its element is built (Initialize) and follows its paths only while
	// the element is in a live tree (IDataTemplateBindings.Attach / Detach). A template's helper whose paths start at the
	// page too (`pageType`) keeps the page beside the item, and follows the objects along those paths as it follows the
	// item's, while its element is in a live tree, so a page or view model that outlives the element holds none of it
	// once it has left. Its OneTime bindings from the page it reads as it is initialized and again whenever its element
	// joins a live tree, with its others in the order the markup gives them (ReadAll), and follows nothing for them.
	private static string BindingsClass(string className, string rootType, List<Bind> binds, bool template, string indent, string? pageType = null)
	{
		const string dependencyObject = "global::BinaryVibrance.Vysara.DependencyObject";
		const string dependencyProperty = "global::BinaryVibrance.Vysara.DependencyProperty";
		const string callbackType = "global::BinaryVibrance.Vysara.DependencyPropertyChangedCallback";
		var sb = new StringBuilder();
		void Line(string text = "") => sb.AppendLine(text.Length == 0 ? "" : indent + text);
		var page = pageType is null ? null : "_page";
		// The bindings followed (OneWay, TwoWay), and those read once (OneTime): on the page, as the bindings are read; in a
		// template, those that start at the page, as the element is built and whenever it joins a live tree.
		var followed = Enumerable.Range(0, binds.Count).Where(i => binds[i].OneWay).ToList();
		var once = Enumerable.Range(0, binds.Count).Where(i => !binds[i].OneWay).ToList();

		// What Subscribe follows: each distinct INPC source (the root, the page for a template whose paths start there too,
		// and every object up each path, the owner of each segment after the first), and each dependency property behind a
		// member read from an element, with what reaches the element. Each owner is read null-conditionally through its
		// reference-typed parents, so a null intermediate is a null source that Track() and TrackProperty() skip rather
		// than throwing.
		// Each dependency property is followed by a callback of its own, which knows what its change does: one a path reads
		// through rewires and refreshes everything (OnPathChanged), and one only read as a value updates the bindings that
		// show it. So a change reaches no binding by its name, and one whose name some path reads through elsewhere
		// doesn't rewire them all, which would allocate on every change of an animated value.
		var trackExprs = new List<string>();
		var propertyTracks = new List<(string Owner, string Property)>();
		var rewiringProperties = new HashSet<(string Owner, string Property)>();
		var propertyUpdates = new Dictionary<(string Owner, string Property), List<int>>();
		if (followed.Count > 0)
			trackExprs.Add("_root");
		if (page is not null && followed.Any(i => binds[i].Tracked.Any(static p => p.FromPage)))
			trackExprs.Add(page);
		foreach (var i in followed)
		{
			foreach (var path in binds[i].Tracked)
			{
				for (var depth = 0; depth < path.Length; depth++)
				{
					var owner = depth == 0 ? path.Root("_root", page) : PathRead("_root", path, depth, page);
					if (depth > 0 && !trackExprs.Contains(owner))
						trackExprs.Add(owner);
					if (!IsFollowedProperty(path, depth))
						continue;
					var track = (owner, path.DependencyProperties[depth]!);
					if (!propertyTracks.Contains(track))
						propertyTracks.Add(track);
					if (depth < path.Length - 1)
						rewiringProperties.Add(track);
					else
					{
						if (!propertyUpdates.TryGetValue(track, out var updates))
							propertyUpdates[track] = updates = [];
						if (!updates.Contains(i))
							updates.Add(i);
					}
				}
			}
		}
		// The callback each followed property is given: OnPathChanged, or the one updating its bindings, one per distinct set.
		var updateCallbacks = new List<List<int>>();
		string PropertyCallback((string Owner, string Property) track)
		{
			if (rewiringProperties.Contains(track))
				return "OnPathChanged";
			var updates = propertyUpdates[track];
			var at = updateCallbacks.FindIndex(u => u.SequenceEqual(updates));
			if (at < 0)
			{
				updateCallbacks.Add(updates);
				at = updateCallbacks.Count - 1;
			}
			return $"OnValueChanged_{at}";
		}
		var propertyCallbacks = propertyTracks.Select(PropertyCallback).ToList();

		Line(template
			? $"private sealed class {className} : global::BinaryVibrance.Vysara.Controls.IDataTemplateBindings"
			: $"private sealed class {className}");
		Line("{");
		Line($"\tprivate readonly {rootType} _root;");
		Line("\tprivate readonly global::System.Collections.Generic.List<global::System.ComponentModel.INotifyPropertyChanged> _tracked = new();");
		if (propertyTracks.Count > 0)
			Line($"\tprivate readonly global::System.Collections.Generic.List<({dependencyObject} Owner, {dependencyProperty} Property, long Token)> _trackedProperties = new();");
		// Each property callback's delegate, made the first time it is registered and kept, so following again allocates none.
		foreach (var callback in propertyCallbacks.Distinct())
			Line($"\tprivate {callbackType}? {CallbackField(callback)};");
		var targets = binds.GroupBy(static b => b.TargetVar).Select(static g => g.First()).ToList();
		// A template's elements, and the page, are handed over by an object initializer, not the constructor, so a binding
		// added to the template under hot reload adds a field rather than changing a signature, which the runtime can't
		// apply live.
		if (template)
		{
			if (pageType is not null)
				Line($"\tinternal {pageType} _page = null!;");
			foreach (var t in targets)
				Line($"\tinternal {Fq(t.TargetElementType)} _e_{t.TargetVar} = null!;");
			Line($"\tpublic {className}({rootType} root) => _root = root;");
		}
		else
		{
			// The page's TwoWay controls are wired back to their sources once, as InitializeComponent makes the helper.
			Line("\tprivate bool _initialized;");
			Line($"\tpublic {className}({rootType} root)");
			Line("\t{");
			Line("\t\t_root = root;");
			for (var i = 0; i < binds.Count; i++)
			{
				if (binds[i].TwoWay)
					Line($"\t\t{HelperTarget(binds[i], template)}.{binds[i].TargetProp}Changed += On_{i}_ControlChanged;");
			}
			Line("\t}");
		}
		Line();

		// Reentrancy guards for TwoWay bindings, one per binding.
		for (var i = 0; i < binds.Count; i++)
		{
			if (binds[i].TwoWay)
				Line($"\tprivate bool _updating_{i};");
		}
		if (binds.Any(static b => b.TwoWay))
			Line();

		if (template)
		{
			// Initialize: wire each TwoWay control back to its source, then push every value.
			Line("\tpublic void Initialize()");
			Line("\t{");
			for (var i = 0; i < binds.Count; i++)
			{
				if (binds[i].TwoWay)
					Line($"\t\t{HelperTarget(binds[i], template)}.{binds[i].TargetProp}Changed += On_{i}_ControlChanged;");
			}
			Line(once.Count > 0 ? "\t\tReadAll();" : "\t\tRefresh();");
			Line("\t}");
			Line();
			Line("\tpublic void Attach()");
			Line("\t{");
			Line("\t\tSubscribe();");
			Line(once.Count > 0 ? "\t\tReadAll();" : "\t\tRefresh();");
			Line("\t}");
			Line();
			Line("\tpublic void Detach() => Unsubscribe();");
			Line();
		}
		else
		{
			// WinUI's Bindings, as the view's code-behind calls them.
			Line("\tpublic bool IsInitialized => _initialized;");
			Line();
			Line("\tpublic void Initialize()");
			Line("\t{");
			Line("\t\tif (!_initialized)");
			Line("\t\t\tUpdate();");
			Line("\t}");
			Line();
			Line("\tpublic void Update()");
			Line("\t{");
			// Every binding, in the order the markup gives them, as WinUI's are: an element's ItemsSource before the
			// SelectedIndex that picks among its items.
			Line("\t\t_initialized = true;");
			Line("\t\tSubscribe();");
			for (var i = 0; i < binds.Count; i++)
				Line($"\t\tUpdate_{i}();");
			Line("\t}");
			Line();
			Line("\tpublic void StopTracking()");
			Line("\t{");
			Line("\t\tUnsubscribe();");
			Line("\t\t_initialized = false;");
			Line("\t}");
			Line();
			Line("\tpublic void Loading(global::BinaryVibrance.Vysara.FrameworkElement sender, object args) => Initialize();");
			Line();
		}

		// Update_N pushes one value; a TwoWay one inside its guard, so the control's change event doesn't write it back.
		for (var i = 0; i < binds.Count; i++)
		{
			var assign = AssignStatement(binds[i], "_root", HelperTarget(binds[i], template), page);
			if (!binds[i].TwoWay)
			{
				Line($"\tprivate void Update_{i}() {{ {assign} }}");
				continue;
			}
			Line($"\tprivate void Update_{i}()");
			Line("\t{");
			Line($"\t\tif (_updating_{i}) return;");
			Line($"\t\t_updating_{i} = true;");
			Line($"\t\ttry {{ {assign} }}");
			Line($"\t\tfinally {{ _updating_{i} = false; }}");
			Line("\t}");
		}
		Line("\tprivate void Refresh()");
		Line("\t{");
		foreach (var i in followed)
			Line($"\t\tUpdate_{i}();");
		Line("\t}");
		Line();
		// A template's OneTime bindings are read with the rest, in the order the markup gives them, as the element is built
		// and as it joins a live tree, so a row's ItemsSource from the view arrives before the SelectedIndex that picks
		// among its items.
		if (template && once.Count > 0)
		{
			Line("\tprivate void ReadAll()");
			Line("\t{");
			for (var i = 0; i < binds.Count; i++)
				Line($"\t\tUpdate_{i}();");
			Line("\t}");
			Line();
		}

		// The reverse wire: the control's value into the source; then the source read again and shown, so a source that
		// refuses or coerces the value (a choice that can't be unselected, a clamp) is shown as it is. The source's own
		// change notice, raised while the guard was up, was not heard. The page's waits until its bindings have been read.
		for (var i = 0; i < binds.Count; i++)
		{
			var b = binds[i];
			if (!b.TwoWay)
				continue;
			Line($"\tprivate void On_{i}_ControlChanged(object? sender, global::System.EventArgs e)");
			Line("\t{");
			Line(template ? $"\t\tif (_updating_{i}) return;" : $"\t\tif (!_initialized || _updating_{i}) return;");
			Line($"\t\t_updating_{i} = true;");
			Line($"\t\ttry {{ {WriteBack(b, $"{HelperTarget(b, template)}.{b.TargetProp}", page)} }}");
			Line($"\t\tfinally {{ _updating_{i} = false; }}");
			Line($"\t\tUpdate_{i}();");
			Line("\t}");
			Line();
		}

		Line("\tprivate void Subscribe()");
		Line("\t{");
		Line("\t\tUnsubscribe();");
		foreach (var expr in trackExprs)
			Line($"\t\tTrack({expr});");
		for (var t = 0; t < propertyTracks.Count; t++)
			Line($"\t\tTrackProperty({propertyTracks[t].Owner}, {propertyTracks[t].Property}, {CallbackField(propertyCallbacks[t])} ??= {propertyCallbacks[t]});");
		Line("\t}");
		Line();
		Line("\tprivate void Unsubscribe()");
		Line("\t{");
		Line("\t\tforeach (var t in _tracked) t.PropertyChanged -= OnPropertyChanged;");
		Line("\t\t_tracked.Clear();");
		if (propertyTracks.Count > 0)
		{
			Line("\t\tforeach (var (owner, property, token) in _trackedProperties) owner.UnregisterPropertyChangedCallback(property, token);");
			Line("\t\t_trackedProperties.Clear();");
		}
		Line("\t}");
		Line();
		Line("\tprivate void Track(object? o)");
		Line("\t{");
		Line("\t\tif (o is global::System.ComponentModel.INotifyPropertyChanged inpc) { inpc.PropertyChanged += OnPropertyChanged; _tracked.Add(inpc); }");
		Line("\t}");
		Line();
		if (propertyTracks.Count > 0)
		{
			Line($"\tprivate void TrackProperty({dependencyObject}? o, {dependencyProperty} property, {callbackType} callback)");
			Line("\t{");
			Line("\t\tif (o is not null) _trackedProperties.Add((o, property, o.RegisterPropertyChangedCallback(property, callback)));");
			Line("\t}");
			Line();
			if (rewiringProperties.Count > 0)
			{
				Line($"\tprivate void OnPathChanged({dependencyObject} sender, {dependencyProperty} property)");
				Line("\t{");
				Line("\t\tSubscribe();");
				Line("\t\tRefresh();");
				Line("\t}");
				Line();
			}
			for (var c = 0; c < updateCallbacks.Count; c++)
			{
				Line($"\tprivate void OnValueChanged_{c}({dependencyObject} sender, {dependencyProperty} property)");
				Line("\t{");
				foreach (var i in updateCallbacks[c])
					Line($"\t\tUpdate_{i}();");
				Line("\t}");
				Line();
			}
		}

		// What PropertyChanged names. A change to a segment before any path's leaf swaps an object the paths read through,
		// so it rewires (Subscribe) and refreshes everything; a change to a leaf updates the bindings that read it. A
		// member followed through its dependency property has its own callback above, and is no name here.
		var intermediateNames = new HashSet<string>();
		foreach (var b in followed.Select(i => binds[i]))
		{
			foreach (var path in b.Tracked)
			{
				for (var i = 0; i < path.Length - 1; i++)
				{
					if (!IsFollowedProperty(path, i))
						intermediateNames.Add(path.Segments[i]);
				}
			}
		}
		var leafUpdates = new Dictionary<string, List<int>>();
		foreach (var i in followed)
		{
			foreach (var path in binds[i].Tracked)
			{
				if (path.Length == 0 || IsFollowedProperty(path, path.Length - 1))
					continue;
				var leaf = path.Segments[path.Length - 1];
				if (intermediateNames.Contains(leaf))
					continue;
				if (!leafUpdates.TryGetValue(leaf, out var list))
					leafUpdates[leaf] = list = [];
				if (!list.Contains(i))
					list.Add(i);
			}
		}
		Line("\tprivate void OnPropertyChanged(object? sender, global::System.ComponentModel.PropertyChangedEventArgs e) => Changed(e.PropertyName);");
		Line();
		Line("\tprivate void Changed(string? name)");
		Line("\t{");
		Line("\t\tswitch (name)");
		Line("\t\t{");
		foreach (var name in intermediateNames)
			Line($"\t\t\tcase \"{name}\": Subscribe(); Refresh(); break;");
		foreach (var kv in leafUpdates)
			Line($"\t\t\tcase \"{kv.Key}\": {string.Join(" ", kv.Value.Select(static i => $"Update_{i}();"))} break;");
		Line("\t\t\tcase null: case \"\": Subscribe(); Refresh(); break;");
		Line("\t\t}");
		Line("\t}");
		Line("}");
		return sb.ToString();
	}
}
