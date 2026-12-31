using System.Globalization;
using System.Xml.Linq;

using Microsoft.CodeAnalysis;

using BinaryVibrance.Vysara.Markup;

namespace BinaryVibrance.Vysara.SourceGen;

partial class XamlSourceGenerator
{
	// --- Storyboards: animations, keyframes, easing functions and Storyboard.TargetProperty paths ---

	private enum AnimationKind { Double, Color, DoubleKeyFrames, ObjectKeyFrames }

	// One step of a property path: `Property` alone, or `(Owner.Property)` with an optional xmlns prefix on the owner.
	private readonly record struct PathStep(string? Prefix, string? Owner, string Property)
	{
		public override string ToString() => Owner is null ? Property : Prefix is null ? $"({Owner}.{Property})" : $"({Prefix}:{Owner}.{Property})";
	}

	// Build a Storyboard local from `sbEl`, the <Storyboard> a visual state or a visual transition holds, and return its
	// variable name. `ownerVar` is the element whose visual states hold it, where a {StaticResource} among its values is
	// looked up from.
	private static string EmitStoryboard(Gen gen, Scope scope, string ownerVar, XElement sbEl)
	{
		var sbVar = NewName(gen, "__sb");
		scope.Emit($"var {sbVar} = new global::BinaryVibrance.Vysara.Animation.Storyboard();");

		// The storyboard itself takes nothing: timing and targets are set on each animation it holds.
		foreach (var attr in sbEl.Attributes())
		{
			if (attr.IsNamespaceDeclaration || IsIgnorable(sbEl, attr.Name.Namespace) || IsDirective(gen, sbEl, attr))
				continue;
			gen.Report(OutsideSubset, attr, $"'{attr.Name.LocalName}' on a Storyboard", " (set it on each animation the storyboard holds)");
		}
		ReportText(gen, sbEl, "a Storyboard holds animations");
		foreach (var animEl in sbEl.Elements())
		{
			if (!IsIgnorable(animEl, animEl.Name.Namespace))
				EmitAnimation(gen, scope, ownerVar, sbVar, animEl);
		}
		return sbVar;
	}

	private static void EmitAnimation(Gen gen, Scope scope, string ownerVar, string sbVar, XElement animEl)
	{
		var name = animEl.Name.LocalName;
		AnimationKind kind;
		switch (name)
		{
			case "DoubleAnimation": kind = AnimationKind.Double; break;
			case "ColorAnimation": kind = AnimationKind.Color; break;
			case "DoubleAnimationUsingKeyFrames": kind = AnimationKind.DoubleKeyFrames; break;
			case "ObjectAnimationUsingKeyFrames": kind = AnimationKind.ObjectKeyFrames; break;
			default: gen.Report(BadPropertyElement, animEl, name); return;
		}
		var hasKeyFrames = kind is AnimationKind.DoubleKeyFrames or AnimationKind.ObjectKeyFrames;

		var animVar = NewName(gen, "__anim");
		scope.Emit($"var {animVar} = new global::BinaryVibrance.Vysara.Animation.{name}();");

		// Every other attribute is a property of the animation (From, To, Duration, RepeatBehavior, …), its value converted
		// through the shared table.
		var animType = gen.Compilation.GetTypeByMetadataName($"BinaryVibrance.Vysara.Animation.{name}")!;
		XAttribute? targetName = null, targetProp = null;
		var hasDuration = false;
		foreach (var attr in animEl.Attributes())
		{
			if (attr.IsNamespaceDeclaration || IsIgnorable(animEl, attr.Name.Namespace) || IsDirective(gen, animEl, attr))
				continue;
			switch (attr.Name.LocalName)
			{
				case "Storyboard.TargetName": targetName = attr; continue;
				case "Storyboard.TargetProperty": targetProp = attr; continue;
				case "Duration": hasDuration = true; break;
			}
			EmitObjectAttribute(gen, scope, animVar, animType, attr);
		}

		// The target first: an object animation's values convert for the type of the property it sets. An animation that names
		// no element, or no property of it, is reported, since it would run and set nothing.
		(INamedTypeSymbol Type, string Expr)? target = null;
		if (targetName is not null)
		{
			var tn = targetName.Value.Trim();
			if (scope.NamedElements.TryGetValue(tn, out var named))
			{
				target = named;
				scope.Emit($"{animVar}.Target = {named.Expr};");
			}
			else
				gen.Report(BadStoryboardTarget, targetName, tn);
		}
		ITypeSymbol? valueType = null;
		IFieldSymbol? propertyField = null;
		if (targetProp is null)
			gen.Report(BadPropertyElement, animEl, $"{name} (needs a Storyboard.TargetProperty)");
		else if (targetName is null)
			gen.Report(BadPropertyPath, targetProp, targetProp.Value.Trim(), "there is no Storyboard.TargetName to look the property up on");
		else if (target is { } element && TryResolveTargetPath(gen, targetProp, element, kind, name, out var path, out valueType, out propertyField))
			scope.Emit($"{animVar}.TargetProperty = {path};");

		// Children: an easing function, or a keyframe animation's keys (directly, or inside <X.KeyFrames>).
		var keyFrames = 0;
		var lastKeyTime = 0.0;
		var eased = false;
		ReportText(gen, animEl, hasKeyFrames ? "it holds key frames" : "an animation's values are attributes");
		foreach (var child in animEl.Elements())
		{
			var local = child.Name.LocalName;
			if (!hasKeyFrames && local == name + ".EasingFunction")
			{
				if (eased)
					ReportTwice(gen, child, local);
				eased = true;
				EmitEasingFunction(gen, scope, $"{animVar}.EasingFunction", child);
			}
			else if (hasKeyFrames && (local == name + ".KeyFrames" || local.IndexOf('.') < 0))
			{
				if (local.IndexOf('.') >= 0)
					ReportText(gen, child, "it holds key frames");
				foreach (var keyEl in local.IndexOf('.') < 0 ? [child] : child.Elements())
				{
					keyFrames++;
					var keyTime = kind == AnimationKind.ObjectKeyFrames
						? EmitObjectKeyFrame(gen, scope, ownerVar, animVar, keyEl, targetProp?.Value.Trim() ?? "", valueType, propertyField)
						: EmitKeyFrame(gen, scope, animVar, keyEl);
					lastKeyTime = Math.Max(lastKeyTime, keyTime);
				}
			}
			else
				gen.Report(BadPropertyElement, child, local);
		}
		// A keyframe animation with no Duration lasts until its last key, as in WinUI; the runtime measures key times
		// against the duration, so it is written out.
		if (hasKeyFrames && !hasDuration && keyFrames > 0)
			scope.Emit($"{animVar}.Duration = global::System.TimeSpan.FromSeconds({Fmt(lastKeyTime)});");

		scope.Emit($"{sbVar}.Children.Add({animVar});");
	}

	// The <Setter>s of a state's <VisualState.Setters>, added to the state's Setters (`stateVar`). VisualStateManager applies
	// them as the state is entered, before it begins the state's storyboard, as WinUI's does. A property two setters of one
	// state set is reported.
	private static void EmitStateSetters(Gen gen, Scope scope, string ownerVar, string stateVar, XElement settersEl)
	{
		var set = new HashSet<string>();
		foreach (var setterEl in ObjectChildren(settersEl))
		{
			if (EmitStateSetter(gen, scope, ownerVar, stateVar, setterEl) is ({ } driven, { } target) && !set.Add(driven))
				gen.Report(OutsideSubset, target, $"Setting {target.Value.Trim()} with two Setters of one VisualState", " (set it once)");
		}
		if (TextContent(settersEl) is not null)
			gen.Report(BadPropertyElement, settersEl, "VisualState.Setters (it holds Setters, not text)");
	}

	// The property a setter drives, the object and the path it takes, so two setters that drive the same one compare equal.
	private static string DrivenKey(string targetExpr, string pathExpr) => $"{targetExpr}|{pathExpr}";

	// One <Setter Target="Name.Property" Value="…" /> of a visual state, as WinUI writes it: the named element's property,
	// an attached one as Name.(Grid.Column), or a path stepping into the objects properties hold, as an animation's does. It
	// is added to the state's Setters (`stateVar`) as a VisualStateSetter, its value converted as an object keyframe's is:
	// text for the property's type, {StaticResource} (looked up from `ownerVar`), {x:Null}, {x:Static}, or text or one object
	// in <Setter.Value>. Returns the property it drives (DrivenKey) and its Target, or nulls where it is reported.
	private static (string? Driven, XAttribute? Target) EmitStateSetter(Gen gen, Scope scope, string ownerVar, string stateVar, XElement setterEl)
	{
		if (setterEl.Name.LocalName != "Setter")
		{
			gen.Report(BadPropertyElement, setterEl, $"VisualState.Setters holding a {setterEl.Name.LocalName} (it holds Setters)");
			return (null, null);
		}

		XAttribute? targetAttr = null, valueAttr = null;
		var reported = false;
		foreach (var attr in setterEl.Attributes())
		{
			if (attr.IsNamespaceDeclaration || IsIgnorable(setterEl, attr.Name.Namespace) || IsDirective(gen, setterEl, attr))
				continue;
			switch (attr.Name.LocalName)
			{
				case "Target":
					targetAttr = attr;
					break;
				case "Value":
					valueAttr = attr;
					break;
				case "Property":
					gen.Report(OutsideSubset, attr, "'Property' on a visual state's Setter",
						" (a state's Setter names the element and its property with Target, as Target=\"Box.Opacity\")");
					reported = true;
					break;
				default:
					gen.Report(UnknownProperty, attr, "Setter", attr.Name.LocalName);
					break;
			}
		}
		if (!TrySetterValueElement(gen, setterEl, out var valueEl) || reported)
			return (null, null);
		if (targetAttr is null || (valueAttr is null) == (valueEl is null))
		{
			gen.Report(BadPropertyElement, setterEl, "Setter (a visual state's needs a Target, and a Value as an attribute or a <Setter.Value>)");
			return (null, null);
		}
		ReportText(gen, setterEl, "a Setter's value is its Value, or a <Setter.Value>");

		// Target is the element's x:Name, then the property path from it: Box.Opacity, Box.(Grid.Row),
		// Box.(Border.Background).(SolidColorBrush.Color).
		var target = targetAttr.Value.Trim();
		var dot = target.IndexOf('.');
		var elementName = dot > 0 ? target.Substring(0, dot) : "";
		if (!IsIdentifier(elementName) || dot == target.Length - 1)
		{
			gen.Report(BadPropertyPath, targetAttr, target, "a visual state's Setter names an element and its property, as Target=\"Box.Opacity\" or Target=\"Box.(Grid.Row)\"");
			return (null, null);
		}
		if (!scope.NamedElements.TryGetValue(elementName, out var named))
		{
			gen.Report(BadPropertyPath, targetAttr, target, $"'{elementName}' names no x:Name'd element in this view");
			return (null, null);
		}
		if (!TryResolveTargetPath(gen, targetAttr, named, AnimationKind.ObjectKeyFrames, "Setter", out var path, out var valueType, out var propertyField,
			setterPath: target.Substring(dot + 1)))
			return (null, null);
		if (ObjectKeyFrameValue(gen, scope, ownerVar, valueAttr, valueEl, valueType!, target, propertyField) is not { } value)
			return (null, null);

		var setterVar = NewName(gen, "__setter");
		scope.Emit($"var {setterVar} = new global::BinaryVibrance.Vysara.Animation.VisualStateSetter();");
		scope.Emit($"{setterVar}.Target = {named.Expr};");
		scope.Emit($"{setterVar}.TargetProperty = {path};");
		scope.Emit($"{setterVar}.Value = {value};");
		scope.Emit($"{stateVar}.Setters.Add({setterVar});");
		return (DrivenKey(named.Expr, path), targetAttr);
	}

	// One <Linear|Discrete|EasingDoubleKeyFrame>, added to the animation's keys. Returns its key time in seconds.
	private static double EmitKeyFrame(Gen gen, Scope scope, string animVar, XElement keyEl)
	{
		var name = keyEl.Name.LocalName;
		if (name is not ("LinearDoubleKeyFrame" or "DiscreteDoubleKeyFrame" or "EasingDoubleKeyFrame"))
		{
			gen.Report(BadPropertyElement, keyEl, name);
			return 0;
		}

		var keyVar = NewName(gen, "__key");
		scope.Emit($"var {keyVar} = new global::BinaryVibrance.Vysara.Animation.DoubleKeyFrame();");
		if (name == "DiscreteDoubleKeyFrame")
			scope.Emit($"{keyVar}.IsDiscrete = true;");

		var keyType = gen.Compilation.GetTypeByMetadataName("BinaryVibrance.Vysara.Animation.DoubleKeyFrame")!;
		var keyTime = 0.0;
		foreach (var attr in keyEl.Attributes())
		{
			if (attr.IsNamespaceDeclaration || IsIgnorable(keyEl, attr.Name.Namespace) || IsDirective(gen, keyEl, attr))
				continue;
			if (attr.Name.LocalName == "KeyTime" && !XamlValueSyntax.TryParseDuration(attr.Value, out keyTime))
				keyTime = 0;
			EmitObjectAttribute(gen, scope, keyVar, keyType, attr);
		}

		ReportText(gen, keyEl, "a key's value is its Value");
		var eased = false;
		foreach (var child in keyEl.Elements())
		{
			if (name == "EasingDoubleKeyFrame" && child.Name.LocalName == "EasingDoubleKeyFrame.EasingFunction")
			{
				if (eased)
					ReportTwice(gen, child, child.Name.LocalName);
				eased = true;
				EmitEasingFunction(gen, scope, $"{keyVar}.EasingFunction", child);
			}
			else
				gen.Report(BadPropertyElement, child, child.Name.LocalName);
		}

		scope.Emit($"{animVar}.KeyFrames.Add({keyVar});");
		return keyTime;
	}

	// One <DiscreteObjectKeyFrame>, added to the animation's keys, its Value converted for `valueType`, the type of the
	// property the animation sets (null when the path did not resolve, which is reported already). Returns its key time in
	// seconds.
	private static double EmitObjectKeyFrame(Gen gen, Scope scope, string ownerVar, string animVar, XElement keyEl, string propertyName,
		ITypeSymbol? valueType, IFieldSymbol? propertyField)
	{
		var name = keyEl.Name.LocalName;
		if (name != "DiscreteObjectKeyFrame")
		{
			gen.Report(BadPropertyElement, keyEl, name);
			return 0;
		}

		var keyVar = NewName(gen, "__key");
		scope.Emit($"var {keyVar} = new global::BinaryVibrance.Vysara.Animation.DiscreteObjectKeyFrame();");

		var keyType = gen.Compilation.GetTypeByMetadataName("BinaryVibrance.Vysara.Animation.DiscreteObjectKeyFrame")!;
		var keyTime = 0.0;
		XAttribute? valueAttr = null;
		foreach (var attr in keyEl.Attributes())
		{
			if (attr.IsNamespaceDeclaration || IsIgnorable(keyEl, attr.Name.Namespace) || IsDirective(gen, keyEl, attr))
				continue;
			if (attr.Name.LocalName == "Value")
			{
				valueAttr = attr;
				continue;
			}
			if (attr.Name.LocalName == "KeyTime" && !XamlValueSyntax.TryParseDuration(attr.Value, out keyTime))
				keyTime = 0;
			EmitObjectAttribute(gen, scope, keyVar, keyType, attr);
		}

		XElement? valueEl = null;
		foreach (var child in keyEl.Elements())
		{
			if (child.Name.LocalName == name + ".Value" && valueEl is null)
				valueEl = child;
			else
				gen.Report(BadPropertyElement, child, child.Name.LocalName);
		}

		if ((valueAttr is null) == (valueEl is null))
			gen.Report(BadPropertyElement, keyEl, $"{name} (needs a Value, as an attribute or a <{name}.Value>)");
		else
		{
			ReportText(gen, keyEl, $"a key's value is its Value, or a <{name}.Value>");
			if (valueType is not null && ObjectKeyFrameValue(gen, scope, ownerVar, valueAttr, valueEl, valueType, propertyName, propertyField) is { } code)
				scope.Emit($"{keyVar}.Value = {code};");
		}

		scope.Emit($"{animVar}.KeyFrames.Add({keyVar});");
		return keyTime;
	}

	// A key's Value, written as a setter's is: text converted for the property's type (an enum member, a colour for a
	// brush), {StaticResource}, {x:Null} or {x:Static}, or in <X.Value> text or one object of the type. Null when reported.
	private static string? ObjectKeyFrameValue(Gen gen, Scope scope, string ownerVar, XAttribute? valueAttr, XElement? valueEl,
		ITypeSymbol valueType, string propertyName, IFieldSymbol? propertyField)
	{
		if (valueAttr is not null)
		{
			if (!IsMarkup(valueAttr.Value, out var inner))
				return ConvertOrReport(gen, valueAttr, valueType, valueAttr.Value, propertyName, propertyField);
			if (TryMarkupValue(gen, scope, valueAttr, ownerVar, inner, valueType, propertyName, out var markupCode))
				return markupCode;
			gen.Report(UnsupportedMarkup, valueAttr, valueAttr.Value.Trim());
			return null;
		}

		var children = ObjectChildren(valueEl!);
		var text = TextContent(valueEl!);
		if (children.Count == 0 && text is not null)
			return ConvertOrReport(gen, valueEl!, valueType, text, propertyName, propertyField);
		if (children.Count == 1 && text is null && FitsOrNamesNoType(gen, children[0], valueType))
			return EmitElement(gen, scope, children[0]);
		gen.Report(BadPropertyElement, valueEl!, $"{valueEl!.Name.LocalName} (takes one value of {propertyName}'s type, {valueType.ToDisplayString()})");
		return null;
	}

	// <Owner.EasingFunction> holding one easing element (CubicEase, QuadraticEase, BackEase, …), its attributes set as
	// properties through the shared converter table (EasingMode, Amplitude), and assigned to `member`: an animation's or a
	// keyframe's EasingFunction, or a visual transition's GeneratedEasingFunction.
	private static void EmitEasingFunction(Gen gen, Scope scope, string member, XElement propEl)
	{
		var easings = ObjectChildren(propEl);
		if (easings.Count != 1)
		{
			gen.Report(BadPropertyElement, propEl, propEl.Name.LocalName);
			return;
		}

		ReportText(gen, propEl, "it holds one easing function");
		var easeEl = easings[0];
		var ns = easeEl.Name.Namespace == XNamespace.None ? Ui : easeEl.Name.Namespace;
		var type = ResolveType(gen.Compilation, ns, easeEl.Name.LocalName);
		var contract = gen.Compilation.GetTypeByMetadataName("BinaryVibrance.Vysara.Animation.IEasingFunction");
		if (type is null || type.IsAbstract || contract is null || !type.AllInterfaces.Contains(contract, SymbolEqualityComparer.Default))
		{
			gen.Report(ns == ExtensionNs ? UnknownExtensionMember : UnknownElement, easeEl, easeEl.Name.LocalName);
			return;
		}

		const string takes = "an easing function's properties are attributes";
		foreach (var child in ObjectChildren(easeEl))
			gen.Report(OutsideSubset, child, $"<{child.Name.LocalName}> in a {easeEl.Name.LocalName}", $" ({takes})");
		ReportText(gen, easeEl, takes);
		var assignments = new List<string>();
		foreach (var attr in easeEl.Attributes())
		{
			if (attr.IsNamespaceDeclaration || IsIgnorable(easeEl, attr.Name.Namespace) || IsDirective(gen, easeEl, attr))
				continue;
			if (FindProperty(type, attr.Name.LocalName) is not { } prop)
				gen.Report(UnknownProperty, attr, easeEl.Name.LocalName, attr.Name.LocalName);
			else if (ConvertOrReport(gen, attr, prop.Type, attr.Value, prop.Name) is { } code)
				assignments.Add($"{prop.Name} = {code}");
		}
		scope.Emit($"{member} = new {Fq(type)} {{ {string.Join(", ", assignments)} }};");
	}

	// Resolve a Storyboard.TargetProperty path from its target element, `target`, into a PropertyPath expression, checking each
	// step and that this kind of animation can drive the final property, whose value type is `propertyType`. Reports and
	// returns false otherwise. For a visual state's Setter, `setterPath` is the path after the element's name in its Target,
	// `attr`, which is reported on.
	private static bool TryResolveTargetPath(Gen gen, XAttribute attr, (INamedTypeSymbol Type, string Expr) target, AnimationKind kind,
		string animationName, out string expr, out ITypeSymbol? propertyType, out IFieldSymbol? propertyField, string? setterPath = null)
	{
		expr = "";
		propertyType = null;
		propertyField = null;
		var raw = setterPath ?? attr.Value.Trim();
		if (setterPath is null && raw is "RenderTransform.Translate.X" or "RenderTransform.Translate.Y")
		{
			gen.Report(BrushOrTransformShorthand, attr, raw, "names no property: RenderTransform holds a Transform, whose own property the animation drives",
				$"(UIElement.RenderTransform).(TranslateTransform.{raw[raw.Length - 1]})");
			return false;
		}
		var steps = ParsePropertyPath(raw);
		if (steps is null)
		{
			gen.Report(BadPropertyPath, attr, raw, "write a property name, or (Owner.Property) steps joined by '.'");
			return false;
		}

		var dependencyObject = gen.Compilation.GetTypeByMetadataName("BinaryVibrance.Vysara.DependencyObject");
		var fields = new List<string>();
		var current = target.Type;
		for (var i = 0; i < steps.Count; i++)
		{
			var step = steps[i];
			var owner = step.Owner is null ? current : ResolvePathOwner(gen, step, current, attr.Parent!);
			if (owner is null)
			{
				if (step.Prefix is not null && attr.Parent!.GetNamespaceOfPrefix(step.Prefix) == ExtensionNs)
					gen.Report(UnknownExtensionMember, attr, $"{step.Owner}.{step.Property}");
				else
					gen.Report(BadPropertyPath, attr, raw, $"'{step}' names no known type");
				return false;
			}

			// The view itself is of the view's class, which its markup derives from the type the root is written as.
			var view = i == 0 && target.Expr == "this" ? gen.PageType : null;
			var own = step.Owner is null && view is not null ? FindDependencyProperty(view, step.Property) : null;
			if ((own ?? FindDependencyProperty(owner, step.Property)) is not { } dp)
			{
				gen.Report(BadPropertyPath, attr, raw, $"'{owner.Name}' has no dependency property '{step.Property}'");
				return false;
			}

			var declaring = dp.ContainingType;
			if (DependencyValueType(dp) is not { } valueType)
			{
				gen.Report(BadPropertyPath, attr, raw, $"'{declaring.Name}.{step.Property}' is declared without its value type");
				return false;
			}
			// A step may name a more derived type than the property before it is declared to hold, as WinUI's
			// (Border.Background).(SolidColorBrush.Color) does; the object found is checked when the animation begins. The
			// element the path starts from is of the type it is written as.
			if (!IsAttachedProperty(gen, declaring, step.Property) && !InheritsFrom(current, declaring)
				&& !(i > 0 ? InheritsFrom(declaring, current) : view is not null && InheritsFrom(view, declaring)))
			{
				gen.Report(BadPropertyPath, attr, raw, $"'{declaring.Name}.{step.Property}' does not apply to a {current.Name}");
				return false;
			}
			// An attached property applies to what its setter takes, which may be a more derived type in the same way.
			if (AttachedSetter(gen, declaring, step.Property) is { } setter
				&& setter.Parameters[0].Type is INamedTypeSymbol holder && !AttachesTo(setter, current)
				&& !(i > 0 ? InheritsFrom(holder, current) : view is not null && AttachesTo(setter, view)))
			{
				gen.Report(BadPropertyPath, attr, raw, $"'{declaring.Name}.{step.Property}' is set on a {holder.Name}, not a {current.Name}");
				return false;
			}
			fields.Add($"{Fq(declaring)}.{dp.Name}");

			if (i == steps.Count - 1)
			{
				// A colour animation aimed at a brush property: the colour it means is the brush's, through the WinUI path.
				if (kind == AnimationKind.Color && IsBrush(gen, valueType))
				{
					var before = string.Join(".", steps.Take(i).Select(static s => s.ToString()));
					var last = step.Owner is null && (own is null || InheritsFrom(owner, declaring)) ? $"({current.Name}.{step.Property})" : step.ToString();
					gen.Report(BrushOrTransformShorthand, attr, raw, $"names {declaring.Name}.{step.Property}, which holds a {valueType.Name} rather than a colour",
						$"{(before.Length > 0 ? before + "." : "")}{last}.(SolidColorBrush.Color)");
					return false;
				}
				if (!CanAnimate(kind, valueType))
				{
					gen.Report(BadAnimationProperty, attr, raw, valueType.Name, animationName);
					return false;
				}
				propertyType = valueType;
				propertyField = dp;
				break;
			}
			if (valueType is not INamedTypeSymbol next || dependencyObject is null || !InheritsFrom(next, dependencyObject))
			{
				gen.Report(BadPropertyPath, attr, raw, $"{step} holds a {valueType.Name}, not an object with properties to step into");
				return false;
			}
			current = next;
		}

		expr = $"new global::BinaryVibrance.Vysara.Animation.PropertyPath({string.Join(", ", fields)})";
		return true;
	}

	// Parse a property path into steps: `Property` or `(Owner.Property)`, joined by '.'; an owner may carry an xmlns
	// prefix, as in `(vysara:Owner.Property)`. Null when malformed.
	private static List<PathStep>? ParsePropertyPath(string raw)
	{
		var steps = new List<PathStep>();
		var i = 0;
		while (i < raw.Length)
		{
			if (raw[i] == '(')
			{
				var close = raw.IndexOf(')', i);
				if (close < 0)
					return null;
				var inner = raw.Substring(i + 1, close - i - 1).Trim();
				string? prefix = null;
				var colon = inner.IndexOf(':');
				if (colon >= 0)
				{
					prefix = inner.Substring(0, colon).Trim();
					inner = inner.Substring(colon + 1);
					if (!IsIdentifier(prefix))
						return null;
				}
				var dot = inner.LastIndexOf('.');
				if (dot <= 0)
					return null;
				var owner = inner.Substring(0, dot).Trim();
				var property = inner.Substring(dot + 1).Trim();
				if (!IsIdentifier(owner) || !IsIdentifier(property))
					return null;
				steps.Add(new PathStep(prefix, owner, property));
				i = close + 1;
			}
			else
			{
				var end = raw.IndexOf('.', i);
				if (end < 0)
					end = raw.Length;
				var property = raw.Substring(i, end - i).Trim();
				if (!IsIdentifier(property))
					return null;
				steps.Add(new PathStep(null, null, property));
				i = end;
			}

			if (i < raw.Length)
			{
				if (raw[i] != '.' || i == raw.Length - 1)
					return null;
				i++;
			}
		}
		return steps.Count > 0 ? steps : null;
	}

	// A path step's owner. A prefixed owner resolves through the prefix's XML namespace in scope at `context` (the
	// extension namespace for `vysara:`). An unprefixed one is the type itself or a base of the object the step starts
	// from, else a type in the default namespace (the owner of an attached property, such as Canvas).
	private static INamedTypeSymbol? ResolvePathOwner(Gen gen, PathStep step, INamedTypeSymbol current, XElement context)
	{
		if (step.Prefix is not null)
			return context.GetNamespaceOfPrefix(step.Prefix) is { } ns ? ResolveType(gen.Compilation, ns, step.Owner!) : null;
		for (var t = current; t is not null; t = t.BaseType)
		{
			if (t.Name == step.Owner)
				return t;
		}
		return ResolveType(gen.Compilation, step.Owner!);
	}

	// Whether a property's value type is a brush (BinaryVibrance.Vysara.Media.Brush or a subclass).
	private static bool IsBrush(Gen gen, ITypeSymbol valueType) =>
		valueType is INamedTypeSymbol named && gen.Compilation.GetTypeByMetadataName("BinaryVibrance.Vysara.Media.Brush") is { } brush
		&& InheritsFrom((INamedTypeSymbol)named.WithNullableAnnotation(NullableAnnotation.NotAnnotated), brush);

	// An object animation sets a value of any type, interpolating nothing.
	private static bool CanAnimate(AnimationKind kind, ITypeSymbol valueType) => kind switch
	{
		AnimationKind.ObjectKeyFrames => true,
		AnimationKind.Color => valueType.ToDisplayString() == "BinaryVibrance.Vysara.HdrColor",
		_ => valueType.SpecialType is SpecialType.System_Single or SpecialType.System_Double,
	};

	// An attached property's owner declares a static Set<Name>(target, value), as WinUI's do.
	private static bool IsAttachedProperty(Gen gen, INamedTypeSymbol owner, string property) => AttachedSetter(gen, owner, property) is not null;

	// The setter an attached property is set through. One the generated class can't reach is none: markup can't set a property
	// its owner keeps to itself, and a control may well have a private helper of that name for an ordinary property.
	private static IMethodSymbol? AttachedSetter(Gen gen, INamedTypeSymbol owner, string property) =>
		owner.GetMembers("Set" + property).OfType<IMethodSymbol>().FirstOrDefault(m => m is { IsStatic: true, Parameters.Length: 2 }
			&& (gen.Compilation.IsSymbolAccessibleWithin(m, GeneratedClass(gen)) || InheritedByView(gen, m)));

	private static bool InheritsFrom(INamedTypeSymbol type, INamedTypeSymbol baseType)
	{
		for (INamedTypeSymbol? t = type; t is not null; t = t.BaseType)
			if (SymbolEqualityComparer.Default.Equals(t, baseType))
				return true;
		return false;
	}
}
