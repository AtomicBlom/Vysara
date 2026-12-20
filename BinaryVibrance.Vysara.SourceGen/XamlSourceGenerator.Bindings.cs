using System.Text;
using System.Xml.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace BinaryVibrance.Vysara.SourceGen;

partial class XamlSourceGenerator
{
	private const string Visible = "global::BinaryVibrance.Vysara.Visibility.Visible";
	private const string Collapsed = "global::BinaryVibrance.Vysara.Visibility.Collapsed";

	// --- Resolving one {x:Bind} ---

	// One {x:Bind} on `prop` of the element `targetVar` (of `targetType`): resolved against its root (the page, a
	// DataTemplate's item, or a ControlTemplate's templated control), checked each way it flows, then handed on. On the page
	// it joins the page's bindings (OneTime ones assigned in InitializeComponent, the rest tracked by the _Bindings helper);
	// in a template a OneTime one is assigned in the factory, and a OneWay or TwoWay one in a DataTemplate is tracked by the
	// template's own helper, one per realized element.
	private static void EmitXBind(Gen gen, Scope scope, XAttribute attr, string targetVar, INamedTypeSymbol targetType, BindTarget prop, XBindSpec spec)
	{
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

		// The root a path starts from, and the expression that reaches it where the binding is first assigned.
		var rootType = scope.IsTemplate ? scope.DataRootType : gen.PageType;
		var rootName = scope.IsTemplate ? "the template data type (set x:DataType)" : gen.PageType?.ToDisplayString() ?? "the page";
		var rootExpr = !scope.IsTemplate ? "this" : scope.IsControlTemplate || rootType is not null ? scope.DataRootExpr : "__item";

		var bind = spec.Function is not null
			? ResolveFunctionBind(gen, attr, targetVar, targetType, prop, spec, rootType, rootName)
			: ResolvePathBind(gen, scope, attr, targetVar, targetType, prop, spec, rootType, rootName);
		if (bind is null)
			return;
		bind.FallbackValue = fallbackCode;
		bind.TargetNullValue = targetNullCode;
		if (scope.IsControlTemplate)
			ResolveTemplateRung(gen, attr, targetType, prop, bind);
		AddBind(gen, scope, targetVar, bind, rootExpr);
	}

	// Where a resolved binding goes: on the page, among the page's bindings; in a template, assigned once in the factory
	// (OneTime), or tracked by the template's helper, one per element it builds (OneWay, TwoWay). A OneTime binding from
	// the page goes to the helper too, which reads it when the element is built and again whenever it joins a live tree
	// without following it: a row built while the page is still being built (an items control given its items by a
	// {StaticResource}) finds the elements declared below it unset, and one built before the page's constructor has
	// finished finds what the constructor sets after InitializeComponent unset, and would keep what it found. `rootExpr`
	// reaches the template's root in the factory.
	private static void AddBind(Gen gen, Scope scope, string targetVar, Bind bind, string rootExpr)
	{
		if (!scope.IsTemplate)
			gen.Bindings.Add(bind);
		else if (bind.OneWay || bind.Tracked.Any(static p => p.FromPage))
			scope.TemplateBindings.Add(bind);
		else
			scope.Emit(AssignStatement(bind, rootExpr, targetVar, scope.PageExpr));
	}

	// A {Binding ElementName=Name, Path=path}: WinUI's way for markup to start at an element of the page, which inside a
	// DataTemplate reaches past the item to the page that holds the template, as a row's button reaches the page's
	// command. It is compiled as an {x:Bind} is: ElementName names an x:Name'd element of the page (its root among them,
	// which is the page itself unless the root is sealed) and the path is resolved from that element's type, or the page's
	// for the root, when the view is built. It is OneWay unless its Mode says otherwise, as WinUI's {Binding} is, and
	// follows what raises PropertyChanged along its path, as {x:Bind} does; in a template its helper listens to the page
	// only while the element it built is in a live tree, as it listens to the item. A ControlTemplate, shared by every
	// control it is applied to, has no page to start at.
	private static void EmitBinding(Gen gen, Scope scope, XAttribute attr, string targetVar, INamedTypeSymbol targetType, BindTarget prop, BindingSpec spec)
	{
		if (spec.UnsupportedForm is { } form)
		{
			gen.Report(OutsideSubset, attr, form, spec.UnsupportedReason);
			return;
		}
		if (spec.BadValue is { } bad)
		{
			gen.Report(BadLiteralValue, attr, bad, spec.BadValueOf);
			return;
		}
		var name = spec.ElementName!;
		if (scope.PageExpr is null)
		{
			gen.Report(OutsideSubset, attr, "{Binding ElementName=…} in a ControlTemplate",
				" (a ControlTemplate is shared by every control it is applied to, with no page to name an element of; follow the templated control with {TemplateBinding} or {x:Bind})");
			return;
		}
		if (DeclaredInTemplate(attr.Parent!, name))
		{
			gen.Report(OutsideSubset, attr, $"{{Binding ElementName={name}}} naming an element of its own template",
				" (ElementName starts at an element of the page; one template element reaches another in code)");
			return;
		}
		if (!gen.PageNames.TryGetValue(name, out var element))
		{
			gen.Report(BadLiteralValue, attr, name, "{Binding} ElementName (it names the x:Name of an element of the page, or of its root)");
			return;
		}

		var fallbackCode = spec.Fallback is null ? null : ConvertOrReport(gen, attr, prop.Type, spec.Fallback, $"{prop.Name} FallbackValue", prop.Member);
		var targetNullCode = spec.TargetNull is null ? null : ConvertOrReport(gen, attr, prop.Type, spec.TargetNull, $"{prop.Name} TargetNullValue", prop.Member);
		if ((spec.Fallback is not null && fallbackCode is null) || (spec.TargetNull is not null && targetNullCode is null))
			return;
		if (prop.AttachedSetter is not null && spec.TwoWay)
		{
			gen.Report(TwoWayNoWriteBack, attr, prop.Name, "an attached property has no change event to write back from; bind it OneWay");
			return;
		}

		// The path is read from the page: the root is the page, and any other element is a field of it, which the path
		// starts with.
		var start = element.Field is null ? gen.PageType : element.Type;
		ITypeSymbol[] types = [];
		if (spec.Path.Length > 0 && !TryResolvePath(start, spec.Path.Segments, out types, out _))
		{
			gen.Report(BindPathUnresolved, attr, spec.Path.ToString(), start?.ToDisplayString() ?? "the page");
			return;
		}
		var path = element.Field is { } field
			? new BindPath([field, .. spec.Path.Segments], [element.Type, .. types]) { FromPage = scope.IsTemplate }
			: new BindPath(spec.Path.Segments, types) { FromPage = scope.IsTemplate };
		var leafType = path.Length > 0 ? path.Leaf : (ITypeSymbol?)gen.PageType ?? gen.Compilation.ObjectType;
		if (spec.OneWay && FollowedElementProperty(gen, path) is { } followed)
		{
			gen.Report(OutsideSubset, attr, $"Following {followed}, a dependency property of an element, with Mode={(spec.TwoWay ? "TwoWay" : "OneWay")}",
				" (an element raises no PropertyChanged for it; read it once with Mode=OneTime, or bind to a view model)");
			return;
		}

		if (PathBind(gen, attr, targetVar, targetType, prop, spec.OneWay, spec.TwoWay, path, leafType, gen.PageType, "the element itself") is not { } bind)
			return;
		bind.FallbackValue = fallbackCode;
		bind.TargetNullValue = targetNullCode;
		AddBind(gen, scope, targetVar, bind, scope.IsTemplate ? scope.DataRootType is null ? "__item" : scope.DataRootExpr : "this");
	}

	// Whether an x:Name is declared in a template that holds `el`, whose names are its own, not the page's.
	private static bool DeclaredInTemplate(XElement el, string name)
	{
		for (var t = el; t is not null; t = t.Parent)
		{
			if (t.Name.LocalName is "DataTemplate" or "ControlTemplate" or "ItemsPanelTemplate"
				&& t.Descendants().Any(d => d.Attribute(X + "Name")?.Value == name))
				return true;
		}
		return false;
	}

	// The first member along a path from the page that is a dependency property of an element, "Owner.Member", or null.
	// Vysara's elements raise no PropertyChanged, so a OneWay binding can't follow one: a {Binding} reports it rather than
	// read it once, where WinUI's would follow it.
	private static string? FollowedElementProperty(Gen gen, BindPath path)
	{
		if (gen.Compilation.GetTypeByMetadataName("BinaryVibrance.Vysara.DependencyObject") is not { } dependencyObject)
			return null;
		var notifying = gen.Compilation.GetTypeByMetadataName("System.ComponentModel.INotifyPropertyChanged");
		for (var i = 0; i < path.Length; i++)
		{
			if ((i == 0 ? gen.PageType : path.ResultTypes[i - 1]) is not INamedTypeSymbol owner || !IsAssignableTo(owner, dependencyObject)
				|| (notifying is not null && owner.AllInterfaces.Contains(notifying, SymbolEqualityComparer.Default)))
				continue;
			if (FindDependencyProperty(owner, path.Segments[i]) is not null)
				return $"{owner.Name}.{path.Segments[i]}";
		}
		return null;
	}

	// A path binding: the path read from the root, or the root itself where there is no path (a template's item).
	private static Bind? ResolvePathBind(Gen gen, Scope scope, XAttribute attr, string targetVar, INamedTypeSymbol targetType, BindTarget prop,
		XBindSpec spec, INamedTypeSymbol? rootType, string rootName)
	{
		BindPath path;
		ITypeSymbol leafType;
		if (spec.Path.Length == 0)
		{
			if (!scope.IsTemplate)
			{
				gen.Report(BadXBind, attr, attr.Value.Trim(), "an {x:Bind} with no path binds a template's item; on a page, name a path");
				return null;
			}
			path = new BindPath([], []);
			leafType = (ITypeSymbol?)rootType ?? gen.Compilation.ObjectType;
		}
		else
		{
			if (ResolveBindPath(gen, attr, rootType, rootName, spec.Path) is not { } resolved)
				return null;
			path = resolved;
			leafType = path.Leaf;
		}
		return PathBind(gen, attr, targetVar, targetType, prop, spec.OneWay, spec.TwoWay, path, leafType, rootType, "a template's item itself");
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

	// A function binding: a static method, named through its type's xmlns prefix, called with the values of its argument
	// paths, each read from the binding's root. OneTime or OneWay; it has nothing to write a TwoWay value back to.
	private static Bind? ResolveFunctionBind(Gen gen, XAttribute attr, string targetVar, INamedTypeSymbol targetType, BindTarget prop,
		XBindSpec spec, INamedTypeSymbol? rootType, string rootName)
	{
		var function = spec.Function!;
		if (spec.TwoWay)
		{
			gen.Report(TwoWayNoWriteBack, attr, prop.Name, $"'{function}' is a function, with no path to write back to");
			return null;
		}
		var dot = function.LastIndexOf('.');
		var ownerName = function.Substring(0, dot);
		var methodName = function.Substring(dot + 1);
		if (ResolveTypeName(gen, attr.Parent!, ownerName) is not { } owner)
		{
			gen.Report(BadXBindFunction, attr, function, $"'{ownerName}' names no type (a type is named through its xmlns prefix, as xmlns:local=\"using:App.Views\")");
			return null;
		}

		var arguments = new BindPath[spec.Arguments.Count];
		for (var i = 0; i < arguments.Length; i++)
		{
			if (ResolveBindPath(gen, attr, rootType, rootName, spec.Arguments[i]) is not { } argument)
				return null;
			arguments[i] = argument;
		}

		var named = owner.GetMembers(methodName).OfType<IMethodSymbol>().Where(m => m.MethodKind == MethodKind.Ordinary).ToList();
		var callable = named.Where(m => m is { IsStatic: true, IsGenericMethod: false, ReturnsVoid: false }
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
				named.Count == 0 ? $"{owner.ToDisplayString()} has no method '{methodName}'"
				: callable.Count == 0 ? $"'{methodName}' is not a static method the view can call, taking its arguments by value and returning a value"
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
			Arguments = arguments,
			LeafType = method.ReturnType,
			OneWay = spec.OneWay,
			ToVisibility = toVisibility,
		};
	}

	// A binding's path, or a function's argument path, resolved: read from the binding's root (`rootType`, named `rootName`
	// in a diagnostic), or, as WinUI's x:Bind takes it, from a static property or field of the type its xmlns prefix names
	// (local:Settings.Current.Name), which needs no root, so it reads the same on a page and in any template. The members
	// after the first are read from what it holds, as a root's are. Reports and returns null where it does not resolve.
	private static BindPath? ResolveBindPath(Gen gen, XAttribute attr, INamedTypeSymbol? rootType, string rootName, PathSpec spec)
	{
		if (spec.Owner is null)
		{
			if (TryResolvePath(rootType, spec.Segments, out var resultTypes, out _))
				return new BindPath(spec.Segments, resultTypes);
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

	// A function binding's push: each argument read from `root`; where an argument's path passes through an object that
	// may be null, the call waits for it, and the target takes the FallbackValue meanwhile (or keeps what it shows), as
	// WinUI's x:Bind does.
	private static string FunctionStatement(Bind b, IMethodSymbol function, string root, string target, string? page)
	{
		var checks = new List<string>();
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
		var call = $"{Fq(function.ContainingType)}.{function.Name}({string.Join(", ", args)})";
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

	// A binding helper class, at `indent`: it pushes each binding's value (Update), wires each TwoWay binding's control back
	// to its source, and tracks INotifyPropertyChanged along every path, so a change to a leaf updates the bindings reading
	// it and a change to an intermediate rewires and refreshes them all. The page's subscribes as it is initialized; a
	// template's (`template`) only while its element is in a live tree (IDataTemplateBindings.Attach / Detach). A
	// template's helper whose paths start at the page too (`pageType`) keeps the page beside the item, and follows the
	// objects along those paths as it follows the item's, while its element is in a live tree, so a page or view model that
	// outlives the element holds none of it once it has left. Its OneTime bindings from the page it reads as it is
	// initialized and again whenever its element joins a live tree (ReadOnce), and follows nothing for them.
	private static string BindingsClass(string className, string rootType, List<Bind> binds, bool template, string indent, string? pageType = null)
	{
		var sb = new StringBuilder();
		void Line(string text = "") => sb.AppendLine(text.Length == 0 ? "" : indent + text);
		var page = pageType is null ? null : "_page";
		// A template's OneTime bindings, which start at the page (AddBind), are read when the element is built and again
		// whenever it joins a live tree (ReadOnce), and never followed; every other binding here is followed.
		var followed = Enumerable.Range(0, binds.Count).Where(i => binds[i].OneWay).ToList();
		var once = Enumerable.Range(0, binds.Count).Where(i => !binds[i].OneWay).ToList();

		Line(template
			? $"private sealed class {className} : global::BinaryVibrance.Vysara.Controls.IDataTemplateBindings"
			: $"private sealed class {className}");
		Line("{");
		Line($"\tprivate readonly {rootType} _root;");
		Line("\tprivate readonly global::System.Collections.Generic.List<global::System.ComponentModel.INotifyPropertyChanged> _tracked = new();");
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
		}
		Line($"\tpublic {className}({rootType} root) => _root = root;");
		Line();

		// Reentrancy guards for TwoWay bindings, one per binding.
		for (var i = 0; i < binds.Count; i++)
		{
			if (binds[i].TwoWay)
				Line($"\tprivate bool _updating_{i};");
		}
		if (binds.Any(static b => b.TwoWay))
			Line();

		// Initialize: wire each TwoWay control back to its source, then push every value (and, on the page, subscribe).
		Line("\tpublic void Initialize()");
		Line("\t{");
		for (var i = 0; i < binds.Count; i++)
		{
			if (binds[i].TwoWay)
				Line($"\t\t{HelperTarget(binds[i], template)}.{binds[i].TargetProp}Changed += On_{i}_ControlChanged;");
		}
		if (!template)
			Line("\t\tSubscribe();");
		Line("\t\tUpdate();");
		if (once.Count > 0)
			Line("\t\tReadOnce();");
		Line("\t}");
		Line();
		if (template)
		{
			Line("\tpublic void Attach()");
			Line("\t{");
			Line("\t\tSubscribe();");
			Line("\t\tUpdate();");
			if (once.Count > 0)
				Line("\t\tReadOnce();");
			Line("\t}");
			Line();
			Line("\tpublic void Detach() => StopTracking();");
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
		Line("\tpublic void Update()");
		Line("\t{");
		foreach (var i in followed)
			Line($"\t\tUpdate_{i}();");
		Line("\t}");
		Line();
		if (once.Count > 0)
		{
			Line("\tpublic void ReadOnce()");
			Line("\t{");
			foreach (var i in once)
				Line($"\t\tUpdate_{i}();");
			Line("\t}");
			Line();
		}

		// The reverse wire: the control's value into the source; then the source read again and shown, so a source that
		// refuses or coerces the value (a choice that can't be unselected, a clamp) is shown as it is. The source's own
		// change notice, raised while the guard was up, was not heard.
		for (var i = 0; i < binds.Count; i++)
		{
			var b = binds[i];
			if (!b.TwoWay)
				continue;
			Line($"\tprivate void On_{i}_ControlChanged(object? sender, global::System.EventArgs e)");
			Line("\t{");
			Line($"\t\tif (_updating_{i}) return;");
			Line($"\t\t_updating_{i} = true;");
			Line($"\t\ttry {{ {WriteBack(b, $"{HelperTarget(b, template)}.{b.TargetProp}", page)} }}");
			Line($"\t\tfinally {{ _updating_{i} = false; }}");
			Line($"\t\tUpdate_{i}();");
			Line("\t}");
			Line();
		}

		// Subscribe to each distinct INPC source: the root (and the page, for a template whose paths start there too), plus
		// every object up each path (the owner of each segment after the first). Each owner is read null-conditionally
		// through its reference-typed parents, so a null intermediate is a null source that Track() skips rather than
		// throwing.
		var trackExprs = new List<string>();
		if (followed.Count > 0)
			trackExprs.Add("_root");
		if (page is not null && followed.Any(i => binds[i].Tracked.Any(static p => p.FromPage)))
			trackExprs.Add(page);
		foreach (var b in followed.Select(i => binds[i]))
		{
			foreach (var path in b.Tracked)
			{
				for (var depth = 1; depth < path.Length; depth++)
				{
					var owner = PathRead("_root", path, depth, page);
					if (!trackExprs.Contains(owner))
						trackExprs.Add(owner);
				}
			}
		}
		Line("\tpublic void Subscribe()");
		Line("\t{");
		Line("\t\tStopTracking();");
		foreach (var expr in trackExprs)
			Line($"\t\tTrack({expr});");
		Line("\t}");
		Line();
		Line("\tpublic void StopTracking()");
		Line("\t{");
		Line("\t\tforeach (var t in _tracked) t.PropertyChanged -= OnPropertyChanged;");
		Line("\t\t_tracked.Clear();");
		Line("\t}");
		Line();
		Line("\tprivate void Track(object? o)");
		Line("\t{");
		Line("\t\tif (o is global::System.ComponentModel.INotifyPropertyChanged inpc) { inpc.PropertyChanged += OnPropertyChanged; _tracked.Add(inpc); }");
		Line("\t}");
		Line();

		// A change to a segment before any path's leaf swaps an object the paths read through, so it rewires (Subscribe)
		// and refreshes everything; a change to a leaf updates the bindings that read it.
		var intermediateNames = new HashSet<string>();
		foreach (var b in followed.Select(i => binds[i]))
		{
			foreach (var path in b.Tracked)
			{
				for (var i = 0; i < path.Length - 1; i++)
					intermediateNames.Add(path.Segments[i]);
			}
		}
		var leafUpdates = new Dictionary<string, List<int>>();
		foreach (var i in followed)
		{
			foreach (var path in binds[i].Tracked)
			{
				if (path.Length == 0)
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
		Line("\tprivate void OnPropertyChanged(object? sender, global::System.ComponentModel.PropertyChangedEventArgs e)");
		Line("\t{");
		Line("\t\tswitch (e.PropertyName)");
		Line("\t\t{");
		foreach (var name in intermediateNames)
			Line($"\t\t\tcase \"{name}\": Subscribe(); Update(); break;");
		foreach (var kv in leafUpdates)
			Line($"\t\t\tcase \"{kv.Key}\": {string.Join(" ", kv.Value.Select(static i => $"Update_{i}();"))} break;");
		Line("\t\t\tcase null: case \"\": Subscribe(); Update(); break;");
		Line("\t\t}");
		Line("\t}");
		Line("}");
		return sb.ToString();
	}
}
