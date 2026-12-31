using System.Globalization;
using System.Text;
using System.Xml.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace BinaryVibrance.Vysara.SourceGen;

partial class XamlSourceGenerator
{
	// --- Property elements (<Owner.Prop> children): styles, templates, storyboards, visual states ---

	private static void HandlePropertyElement(Gen gen, Scope scope, string ownerVar, INamedTypeSymbol ownerType, HashSet<ISymbol> given, XElement propEl)
	{
		var localName = propEl.Name.LocalName; // "Owner.Prop"
		var dot = localName.IndexOf('.');
		var owner = localName.Substring(0, dot);
		var prop = localName.Substring(dot + 1);
		// A view whose base the generator can't see is taken for the element that it most likely is.
		var unseen = WithUnseenBase(gen, ownerType) is not null;
		var isElement = unseen || gen.FrameworkElementType is { } frameworkElement && IsAssignableTo(ownerType, frameworkElement);

		// A property of this element, where Owner (in the property element's XML namespace) is its type, or a base, that has
		// it: <Border.Background>, <StackPanel.Children>, <vysara:TestBadge.Content>.
		var ns = propEl.Name.Namespace;
		var named = ResolveType(gen.Compilation, ns, owner);
		var isOwner = named is not null && IsAssignableTo(ownerType, named);
		var member = isOwner && FindAnyProperty(named!, prop) is not null ? FindAnyProperty(ownerType, prop) : null;

		// The forms with a grammar of their own.
		if (member is { SetMethod: not null } && TemplateFor(gen, member, propEl) is { } template)
		{
			ReportIfGiven(gen, given, propEl, ownerType, member);
			switch (template)
			{
				case "ControlTemplate":
					EmitControlTemplateProperty(gen, scope, ownerVar, ownerType, propEl);
					break;
				case "DataTemplate":
					EmitDataTemplateProperty(gen, scope, ownerVar, prop, propEl);
					break;
				default:
					EmitItemsPanelProperty(gen, scope, ownerVar, propEl);
					break;
			}
			return;
		}
		switch (prop)
		{
			case "VisualStateGroups" when owner == "VisualStateManager" && isElement:
				if (FindAttachedSetter(gen, ns, owner, prop, out _) is { } groupsSetter)
					ReportIfGiven(gen, given, propEl, ownerType, groupsSetter);
				EmitVisualStateGroups(gen, scope, ownerVar, propEl);
				return;
			case "Resources" when member is not null
				? member.SetMethod is not null && SymbolEqualityComparer.Default.Equals(member.Type, gen.Compilation.GetTypeByMetadataName("BinaryVibrance.Vysara.ResourceDictionary"))
				: unseen && (isOwner || named is { IsSealed: false } && FindAnyProperty(named, prop) is not null):
				EmitResources(gen, scope, ownerVar, propEl);
				return;
			case "ColumnDefinitions" or "RowDefinitions" when member is not null && ResolveType(gen.Compilation, "Grid") is { } grid && IsAssignableTo(ownerType, grid):
				EmitGridDefinitions(gen, scope, ownerVar, propEl, prop);
				return;
		}
		if (member is not null)
		{
			EmitMemberPropertyElement(gen, scope, ownerVar, ownerType, given, member, propEl);
			return;
		}

		// Otherwise an attached property of the Owner type: <Grid.Row>, <vysara:Owner.Prop>.
		if (FindAttachedSetter(gen, ns, owner, prop, out _) is { } setter)
		{
			if (AttachesTo(setter, ownerType))
			{
				ReportIfGiven(gen, given, propEl, ownerType, setter);
				EmitAttachedPropertyElement(gen, scope, ownerVar, named!, setter, propEl);
			}
			else
				ReportUnknownProperty(gen, propEl, ownerType, localName, setter.Parameters[0].Type);
			return;
		}

		if (named is not null && FindAnyProperty(named, prop) is not null)
			ReportUnknownProperty(gen, propEl, ownerType, localName, named); // Owner has it, but this object is no Owner
		else if (!isOwner && ns == ExtensionNs)
			gen.Report(UnknownExtensionMember, propEl, localName);
		else if (named is null)
			gen.Report(UnknownElement, propEl, owner);
		else if (isOwner)
			ReportUnknownProperty(gen, propEl, named, prop);
		else
			gen.Report(UnknownProperty, propEl, named.ToDisplayString(), prop); // This object is no Owner, whatever Owner's base has
	}

	// The template that a property element for `member` holds, which has a grammar of its own: the one its name stands for,
	// where the property is of that template's type, or can hold one (an object) and is given one. So is one that is given
	// another of Vysara's templates, which is reported there. Null for any other property, an app's own of the same name and
	// another type included.
	private static string? TemplateFor(Gen gen, IPropertySymbol member, XElement propEl)
	{
		var template = member.Name switch
		{
			"Template" => "ControlTemplate",
			"ItemTemplate" or "ContentTemplate" => "DataTemplate",
			"ItemsPanel" => "ItemsPanelTemplate",
			_ => null,
		};
		if (template is null || gen.Compilation.GetTypeByMetadataName($"BinaryVibrance.Vysara.Controls.{template}") is not { } type)
			return null;
		if (SymbolEqualityComparer.Default.Equals(member.Type, type))
			return template;
		var children = ObjectChildren(propEl);
		return children.Count > 0 && children.All(IsTemplate) && gen.Compilation.ClassifyConversion(type, member.Type).IsImplicit
			? template
			: null;

		// An application may have a class of one of these names itself.
		bool IsTemplate(XElement child) =>
			ResolveType(gen.Compilation, child.Name.Namespace, child.Name.LocalName) is { Name: "ControlTemplate" or "DataTemplate" or "ItemsPanelTemplate" } given
				&& !IsOutsideVysara(gen, given);
	}

	// Set a property the markup gives a value. Inside a ControlTemplate a dependency property takes it on its Template rung,
	// as WinUI puts every value a template sets on its parts at the templated-parent level: below Local, so a value the app
	// sets on a part wins, and ClearValue on the part reverts to the template's value. A CLR property whose type differs from
	// its dependency property's takes the value converted, where the conversion is implicit, and is reported (VYSARA027)
	// where it is not, since the value then goes through the CLR setter and is the part's own. Elsewhere, and for a CLR
	// property with no dependency property, which has no levels, the value goes through the property's setter.
	private static void EmitSet(Gen gen, Scope scope, XObject at, INamedTypeSymbol ownerType, string ownerVar, IPropertySymbol prop, string code)
	{
		NoteCodeRuns(gen, scope, ownerVar, prop);

		if (scope.IsControlTemplate && FindDependencyProperty(ownerType, prop.Name) is { } dp && DependencyValueType(dp) is { } valueType)
		{
			if (SymbolEqualityComparer.Default.Equals(valueType, prop.Type))
			{
				scope.Emit($"global::BinaryVibrance.Vysara.Generated.TemplateValues.Set({ownerVar}, {Fq(dp.ContainingType!)}.{dp.Name}, {code});");
				return;
			}
			if (gen.Compilation.ClassifyConversion(prop.Type, valueType).IsImplicit)
			{
				scope.Emit($"global::BinaryVibrance.Vysara.Generated.TemplateValues.Set({ownerVar}, {Fq(dp.ContainingType!)}.{dp.Name}, ({Fq(valueType)})({code}));");
				return;
			}
			gen.Report(TemplateValueOnLocal, at, $"{ownerType.Name}.{prop.Name}",
				$"its type, {prop.Type.ToDisplayString()}, does not convert implicitly to its dependency property's, {valueType.ToDisplayString()}");
		}
		scope.Emit($"{ownerVar}.{prop.Name} = {code};");
	}

	// Set an attached property through its owner's static setter. Inside a ControlTemplate, where the owner declares the
	// dependency property the setter sets (<Prop>Property, of the setter's value type), it goes on the part's Template rung
	// instead, as every other value a template gives its parts; one with no such dependency property is reported
	// (VYSARA027), since the setter makes it the part's own.
	private static void EmitAttachedSet(Gen gen, Scope scope, XObject at, INamedTypeSymbol owner, IMethodSymbol setter, string targetVar, string code)
	{
		NoteCodeRuns(gen, scope, targetVar, setter);

		if (scope.IsControlTemplate)
		{
			var property = setter.Name.Substring("Set".Length);
			if (FindDependencyProperty(owner, property) is { } dp && DependencyValueType(dp) is { } valueType
				&& SymbolEqualityComparer.Default.Equals(valueType, setter.Parameters[1].Type))
			{
				scope.Emit($"global::BinaryVibrance.Vysara.Generated.TemplateValues.Set({targetVar}, {Fq(dp.ContainingType!)}.{dp.Name}, {code});");
				return;
			}
			gen.Report(TemplateValueOnLocal, at, $"{owner.Name}.{property}",
				$"{owner.Name} declares no dependency property {property}Property of the setter's value type");
		}
		scope.Emit($"{Fq(owner)}.{setter.Name}({targetVar}, {code});");
	}

	// <Owner.Prop> for a property of the element: text is converted for the property's type, one object is assigned, and
	// for a collection (a type with a one-argument Add) each object is added — the only form a get-only collection takes.
	// Assigning needs a setter the generated class can reach, as an attribute does.
	private static void EmitMemberPropertyElement(Gen gen, Scope scope, string ownerVar, INamedTypeSymbol ownerType, HashSet<ISymbol> given, IPropertySymbol member, XElement propEl)
	{
		var children = ObjectChildren(propEl);
		var text = TextContent(propEl);
		var unassignable = member.SetMethod is null ? null : UnassignableReason(gen, member, ownerType, ownerVar == "this");
		if (children.Count == 0)
		{
			if (text is null || member.SetMethod is null)
				gen.Report(BadPropertyElement, propEl, $"{propEl.Name.LocalName} (needs a value, or objects for a collection)");
			else if (unassignable is not null)
				gen.Report(OutsideSubset, propEl, $"Setting {ownerType.Name}.{member.Name}", unassignable);
			else
			{
				ReportIfGiven(gen, given, propEl, ownerType, member);
				if (ConvertOrReport(gen, propEl, member.Type, text, member.Name, member) is { } code)
					EmitSet(gen, scope, propEl, member.ContainingType, ownerVar, member, code);
			}
			return;
		}
		if (text is not null)
		{
			gen.Report(BadPropertyElement, propEl, $"{propEl.Name.LocalName} (mixes text with objects)");
			return;
		}

		if (children.Count == 1 && member.SetMethod is not null && ChildFits(gen, children[0], member.Type))
		{
			if (unassignable is not null)
				gen.Report(OutsideSubset, propEl, $"Setting {ownerType.Name}.{member.Name}", unassignable);
			else
			{
				ReportIfGiven(gen, given, propEl, ownerType, member);
				if (EmitElement(gen, scope, children[0]) is { } childVar)
					EmitSet(gen, scope, propEl, member.ContainingType, ownerVar, member, childVar);
			}
			return;
		}
		if (!IsAddable(member.Type))
		{
			gen.Report(BadPropertyElement, propEl, $"{propEl.Name.LocalName} (takes one {member.Type.Name})");
			return;
		}
		given.Add(member);
		var collection = new ContentTarget(member.Name, IsCollection: true);
		foreach (var child in children)
		{
			if (!ReportWrongChild(gen, ownerType, collection, child) && EmitElement(gen, scope, child) is { } childVar)
				scope.Emit($"{ownerVar}.{member.Name}.Add({childVar});");
		}
	}

	// <Owner.Prop> for an attached property: text converted for the setter's value type, or one object.
	private static void EmitAttachedPropertyElement(Gen gen, Scope scope, string ownerVar, INamedTypeSymbol owner, IMethodSymbol setter, XElement propEl)
	{
		var children = ObjectChildren(propEl);
		var text = TextContent(propEl);
		var type = setter.Parameters[1].Type;
		string? code = null;
		if (children.Count == 0 && text is not null)
			code = ConvertOrReport(gen, propEl, type, text, propEl.Name.LocalName);
		else if (children.Count != 1 || text is not null)
			gen.Report(BadPropertyElement, propEl, $"{propEl.Name.LocalName} (takes one value)");
		else if (FitsOrNamesNoType(gen, children[0], type))
			code = EmitElement(gen, scope, children[0]);
		else
			gen.Report(BadPropertyElement, propEl, $"{propEl.Name.LocalName} (takes one {type.Name})");
		if (code is not null)
			EmitAttachedSet(gen, scope, propEl, owner, setter, ownerVar, code);
	}

	// A property element's object children, skipping design-time and other ignorable markup.
	private static List<XElement> ObjectChildren(XElement propEl) =>
		propEl.Elements().Where(e => !IsIgnorable(e, e.Name.Namespace)).ToList();

	// A property element's text, trimmed; null when it holds none.
	private static string? TextContent(XElement propEl)
	{
		var text = string.Concat(propEl.Nodes().OfType<XText>().Select(t => t.Value)).Trim();
		return text.Length > 0 ? text : null;
	}

	// The one `kind` element a property element holds (<X.Template><ControlTemplate>, <VisualState.Storyboard><Storyboard>),
	// skipping design-time and other ignorable markup. Anything else in it, a second one or text, is reported rather than
	// dropped, and so is an empty one; null when it holds no `kind`.
	private static XElement? SingleChild(Gen gen, XElement propEl, string kind)
	{
		XElement? found = null;
		var reported = false;
		foreach (var child in ObjectChildren(propEl))
		{
			if (child.Name.LocalName == kind && found is null)
			{
				found = child;
				continue;
			}
			gen.Report(BadPropertyElement, child, $"{propEl.Name.LocalName} holding a {child.Name.LocalName} (it takes one {kind})");
			reported = true;
		}
		reported |= ReportText(gen, propEl, $"it takes one {kind}");
		if (found is null && !reported)
			gen.Report(BadPropertyElement, propEl, $"{propEl.Name.LocalName} (it takes one {kind})");
		return found;
	}

	// Whether an object element would be a value of `type` (so it is assigned rather than added to a collection).
	private static bool ChildFits(Gen gen, XElement child, ITypeSymbol type)
	{
		var ns = child.Name.Namespace == XNamespace.None ? Ui : child.Name.Namespace;
		return ResolveType(gen.Compilation, ns, child.Name.LocalName) is { } childType
			&& gen.Compilation.ClassifyConversion(childType, type).IsImplicit;
	}

	// Whether an object element is to be emitted as a value of `type`: it fits, or it names no type, which it reports itself
	// as it is emitted.
	private static bool FitsOrNamesNoType(Gen gen, XElement child, ITypeSymbol type)
	{
		var ns = child.Name.Namespace == XNamespace.None ? Ui : child.Name.Namespace;
		return ResolveType(gen.Compilation, ns, child.Name.LocalName) is null || ChildFits(gen, child, type);
	}

	private static void EmitVisualStateGroups(Gen gen, Scope scope, string ownerVar, XElement propEl)
	{
		var groupsVar = NewName(gen, "__vsg");
		scope.Emit($"var {groupsVar} = new global::System.Collections.Generic.List<global::BinaryVibrance.Vysara.Animation.VisualStateGroup>();");
		ReportText(gen, propEl, "it holds VisualStateGroups");
		// GoToState goes to the first state with a name, so a later one of that name would never be entered.
		var reachable = new HashSet<string>(StringComparer.Ordinal);
		foreach (var groupEl in ObjectChildren(propEl))
		{
			if (groupEl.Name.LocalName != "VisualStateGroup") { gen.Report(BadPropertyElement, groupEl, groupEl.Name.LocalName); continue; }
			var groupVar = NewName(gen, "__vsgrp");
			var groupName = StateName(gen, groupEl);
			ReportText(gen, groupEl, "a VisualStateGroup holds VisualStates");
			scope.Emit($"var {groupVar} = new global::BinaryVibrance.Vysara.Animation.VisualStateGroup {{ Name = {Quote(groupName)} }};");
			// The group's states by name, which its transitions' From and To are checked against, ignoring case as WinUI matches
			// them; its transitions are emitted after its states, wherever they are written.
			var stateNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			XElement? transitionsEl = null;
			foreach (var stateEl in groupEl.Elements())
			{
				if (IsIgnorable(stateEl, stateEl.Name.Namespace))
					continue;
				if (stateEl.Name.LocalName == "VisualStateGroup.Transitions" && transitionsEl is null)
				{
					transitionsEl = stateEl;
					continue;
				}
				if (stateEl.Name.LocalName != "VisualState")
				{
					gen.Report(OutsideSubset, stateEl, $"<{stateEl.Name.LocalName}> in a VisualStateGroup",
						" (a group holds VisualStates and one VisualStateGroup.Transitions)");
					continue;
				}
				var stateName = StateName(gen, stateEl);
				stateNames.Add(stateName);
				if (stateName.Length > 0 && !reachable.Add(stateName))
					gen.Report(OutsideSubset, stateEl.Attribute(X + "Name")!, $"A second VisualState named '{stateName}' on one element", " (GoToState goes to the first)");
				ReportText(gen, stateEl, "a VisualState holds a Storyboard and VisualState.Setters");
				// A state holds one Storyboard and one VisualState.Setters; WinUI's triggers are reported rather than dropped.
				XElement? sbEl = null, settersEl = null;
				foreach (var child in stateEl.Elements())
				{
					if (IsIgnorable(child, child.Name.Namespace))
						continue;
					if (child.Name.LocalName == "Storyboard" && sbEl is null)
						sbEl = child;
					else if (child.Name.LocalName == "VisualState.Storyboard" && sbEl is null)
						sbEl = SingleChild(gen, child, "Storyboard");
					else if (child.Name.LocalName == "VisualState.Setters" && settersEl is null)
						settersEl = child;
					else
						gen.Report(OutsideSubset, child, $"<{child.Name.LocalName}> in a VisualState", child.Name.LocalName switch
						{
							"VisualState.StateTriggers" => " (go to the state from code with VisualStateManager.GoToState)",
							_ => " (a state holds one Storyboard and one VisualState.Setters)",
						});
				}
				var sbExpr = sbEl is null ? "null" : EmitStoryboard(gen, scope, ownerVar, sbEl);
				var stateVar = NewName(gen, "__vs");
				scope.Emit($"var {stateVar} = new global::BinaryVibrance.Vysara.Animation.VisualState {{ Name = {Quote(stateName)}, Storyboard = {sbExpr} }};");
				if (settersEl is not null)
					EmitStateSetters(gen, scope, ownerVar, stateVar, settersEl);
				scope.Emit($"{groupVar}.States.Add({stateVar});");
			}
			if (transitionsEl is not null)
				EmitVisualTransitions(gen, scope, ownerVar, groupVar, groupName, stateNames, transitionsEl);
			scope.Emit($"{groupsVar}.Add({groupVar});");
		}
		scope.Emit($"global::BinaryVibrance.Vysara.Animation.VisualStateManager.SetVisualStateGroups({ownerVar}, {groupsVar});");
	}

	// A group's <VisualStateGroup.Transitions>: each <VisualTransition From="A" To="B" GeneratedDuration="0:0:0.2"> added to
	// the group's Transitions (`groupVar`), with its <VisualTransition.GeneratedEasingFunction> and its <Storyboard>, written
	// as its content or in <VisualTransition.Storyboard>. A From or To that names no state of the group (`stateNames`) is
	// reported; an empty one names none, as in WinUI.
	private static void EmitVisualTransitions(Gen gen, Scope scope, string ownerVar, string groupVar, string groupName,
		HashSet<string> stateNames, XElement transitionsEl)
	{
		ReportText(gen, transitionsEl, "it holds VisualTransitions");
		var transitionType = gen.Compilation.GetTypeByMetadataName("BinaryVibrance.Vysara.Animation.VisualTransition")!;
		foreach (var transitionEl in ObjectChildren(transitionsEl))
		{
			if (transitionEl.Name.LocalName != "VisualTransition")
			{
				gen.Report(BadPropertyElement, transitionEl, $"VisualStateGroup.Transitions holding a {transitionEl.Name.LocalName} (it holds VisualTransitions)");
				continue;
			}
			var transitionVar = NewName(gen, "__vt");
			scope.Emit($"var {transitionVar} = new global::BinaryVibrance.Vysara.Animation.VisualTransition();");
			foreach (var attr in transitionEl.Attributes())
			{
				if (attr.IsNamespaceDeclaration || IsIgnorable(transitionEl, attr.Name.Namespace) || IsDirective(gen, transitionEl, attr))
					continue;
				switch (attr.Name.LocalName)
				{
					case "From" or "To":
						if (attr.Value.Length == 0)
							break;
						if (!stateNames.Contains(attr.Value))
							gen.Report(UnknownVisualState, attr, attr.Name.LocalName, attr.Value, groupName);
						scope.Emit($"{transitionVar}.{attr.Name.LocalName} = {Quote(attr.Value)};");
						break;
					case "GeneratedDuration":
						EmitObjectAttribute(gen, scope, transitionVar, transitionType, attr);
						break;
					default:
						gen.Report(UnknownProperty, attr, "VisualTransition", attr.Name.LocalName);
						break;
				}
			}
			XElement? sbEl = null;
			var eased = false;
			foreach (var child in ObjectChildren(transitionEl))
			{
				var local = child.Name.LocalName;
				if (local == "VisualTransition.GeneratedEasingFunction" && !eased)
				{
					eased = true;
					EmitEasingFunction(gen, scope, $"{transitionVar}.GeneratedEasingFunction", child);
				}
				else if (local == "Storyboard" && sbEl is null)
					sbEl = child;
				else if (local == "VisualTransition.Storyboard" && sbEl is null)
					sbEl = SingleChild(gen, child, "Storyboard");
				else
					gen.Report(OutsideSubset, child, $"<{local}> in a VisualTransition",
						" (a transition holds one Storyboard and one VisualTransition.GeneratedEasingFunction)");
			}
			ReportText(gen, transitionEl, "a transition holds one Storyboard and one VisualTransition.GeneratedEasingFunction");
			if (sbEl is not null)
				scope.Emit($"{transitionVar}.Storyboard = {EmitStoryboard(gen, scope, ownerVar, sbEl)};");
			scope.Emit($"{groupVar}.Transitions.Add({transitionVar});");
		}
	}

	// A visual state's or group's name: x:Name, as WinUI markup writes it. A bare Name is reported: WinUI's is read-only,
	// set by x:Name alone. Every other attribute is reported too, since a state or group takes none.
	private static string StateName(Gen gen, XElement el)
	{
		foreach (var attr in el.Attributes())
		{
			if (attr.IsNamespaceDeclaration || IsIgnorable(el, attr.Name.Namespace) || IsDirective(gen, el, attr, named: true))
				continue;
			gen.Report(OutsideSubset, attr, $"'{attr.Name.LocalName}' on a {el.Name.LocalName}",
				attr.Name.LocalName == "Name" ? " (WinUI names a state or group with x:Name)" : "");
		}
		return el.Attribute(X + "Name")?.Value ?? "";
	}

	// --- Templates: ControlTemplate / DataTemplate / ItemsPanelTemplate factories ---

	private static void EmitControlTemplateProperty(Gen gen, Scope scope, string ownerVar, INamedTypeSymbol ownerType, XElement propEl)
	{
		if (SingleChild(gen, propEl, "ControlTemplate") is { } templateEl && ControlTemplateValue(gen, templateEl, ownerType) is { } template)
			scope.Emit($"{ownerVar}.Template = {template};");
	}

	// A ControlTemplate as a value: a template object whose static factory builds the tree for each control it is applied
	// to, so one template is shared by every control that uses it, set directly, kept as a resource or set by a style.
	// TargetType (optional) types the data root so non-Content {TemplateBinding}s and storyboard targets resolve; without
	// one it is `targetType`, the control's type where that is known.
	private static string? ControlTemplateValue(Gen gen, XElement templateEl, INamedTypeSymbol targetType, bool isResource = false)
	{
		var dataRootType = ResolveTypeName(gen, templateEl, templateEl.Attribute("TargetType")?.Value) ?? targetType;
		var method = EmitTemplateFactory(gen, templateEl, isControlTemplate: true,
			paramDecl: "global::BinaryVibrance.Vysara.Controls.Control __tc", castLocal: null, dataRootExpr: "__tc", dataRootType: dataRootType, isResource: isResource);
		return method is null ? null : $"new global::BinaryVibrance.Vysara.Controls.ControlTemplate {{ Factory = {method} }}";
	}

	private static void EmitDataTemplateProperty(Gen gen, Scope scope, string ownerVar, string targetProp, XElement propEl)
	{
		if (SingleChild(gen, propEl, "DataTemplate") is not { } templateEl)
			return;

		// x:DataType types the item so the template's {x:Bind}s resolve; without it, an {x:Bind} inside diagnoses.
		var dataType = ResolveTypeName(gen, templateEl, templateEl.Attribute(X + "DataType")?.Value);
		var castLocal = dataType is null ? null : $"var __data = ({Fq(dataType)})__item!;";
		// A template built on the page, or inside a template built there, takes the page as well as the item, so a
		// {vysara:RootBind} in it starts at the view's root; it always does, so one added later under hot reload changes
		// no factory's signature. One inside a ControlTemplate has no page to take. One written below anything that may have
		// resources takes the way to them too, whether or not it names one, for the same reason.
		var page = scope.PageExpr;
		var resources = EmitOuterResources(gen, scope);
		List<string> parameters = [], arguments = [];
		if (page is not null)
		{
			parameters.Add($"{gen.PageClass} __page");
			arguments.Add(page);
		}
		if (resources is not null)
		{
			parameters.Add($"{ResourcesDelegate} __resources");
			arguments.Add(resources);
		}
		parameters.Add("object? __item");
		arguments.Add("__item");
		var method = EmitTemplateFactory(gen, templateEl, isControlTemplate: false,
			paramDecl: string.Join(", ", parameters), castLocal: castLocal, dataRootExpr: "__data", dataRootType: dataType,
			pageExpr: page is null ? null : "__page", outerResources: resources is null ? null : "__resources", outer: scope);
		if (method is null)
			return;
		var factory = arguments.Count == 1 ? method : $"__item => {method}({string.Join(", ", arguments)})";
		scope.Emit($"{ownerVar}.{targetProp} = new global::BinaryVibrance.Vysara.Controls.DataTemplate {{ Factory = {factory} }};");
	}

	// <X.ItemsPanel><ItemsPanelTemplate><SomePanel …/></ItemsPanelTemplate></X.ItemsPanel> → a static factory that builds
	// the panel with its attributes, as any template root is built.
	private static void EmitItemsPanelProperty(Gen gen, Scope scope, string ownerVar, XElement propEl)
	{
		if (SingleChild(gen, propEl, "ItemsPanelTemplate") is not { } tmplEl)
			return;
		if (TemplateRoots(tmplEl).FirstOrDefault() is { } panelEl)
		{
			var panelType = ResolveType(gen.Compilation, panelEl.Name.Namespace, panelEl.Name.LocalName);
			if (panelType is null) { gen.Report(UnknownElement, panelEl, panelEl.Name.LocalName); return; }
			if (gen.Compilation.GetTypeByMetadataName("BinaryVibrance.Vysara.Controls.Panel") is not { } panel || !IsAssignableTo(panelType, panel))
			{
				gen.Report(BadPropertyElement, panelEl, $"ItemsPanelTemplate (its root must be a Panel; '{panelType.Name}' is not)");
				return;
			}
		}
		var resources = EmitOuterResources(gen, scope);
		var method = EmitTemplateFactory(gen, tmplEl, isControlTemplate: false,
			paramDecl: resources is null ? "" : $"{ResourcesDelegate} __resources", castLocal: null, dataRootExpr: "", dataRootType: null,
			returnType: "global::BinaryVibrance.Vysara.Controls.Panel", outerResources: resources is null ? null : "__resources", outer: scope);
		if (method is not null)
			scope.Emit($"{ownerVar}.ItemsPanel = new global::BinaryVibrance.Vysara.Controls.ItemsPanelTemplate {{ Factory = {(resources is null ? method : $"() => {method}({resources})")} }};");
	}

	// Emit a static factory method that news the template subtree and returns its root as `returnType`, then return its
	// name. `pageExpr` reaches the page inside it, where it takes one, and `outerResources` the resources above it.
	private static string? EmitTemplateFactory(
		Gen gen, XElement templateEl, bool isControlTemplate, string paramDecl, string? castLocal, string dataRootExpr, INamedTypeSymbol? dataRootType,
		string returnType = "global::BinaryVibrance.Vysara.FrameworkElement", string? pageExpr = null, string? outerResources = null, Scope? outer = null, bool isResource = false)
	{
		ReportTemplateMarkup(gen, templateEl, isControlTemplate, isResource);
		var roots = TemplateRoots(templateEl);
		var rootChild = roots.FirstOrDefault();
		if (rootChild is null)
		{
			// Text in place of the root is reported already.
			if (TextContent(templateEl) is null)
				gen.Report(BadPropertyElement, templateEl, templateEl.Name.LocalName);
			return null;
		}
		for (var i = 1; i < roots.Count; i++)
			gen.Report(OutsideSubset, roots[i], $"A second root, {roots[i].Name.LocalName}, in a {templateEl.Name.LocalName}", " (a template builds one element; wrap them in a panel)");

		var method = NewName(gen, "__Template");
		var body = new StringBuilder();
		if (castLocal is not null)
			body.AppendLine("\t\t" + castLocal);
		var scope = new Scope
		{
			Body = body,
			// What the factory takes, and the item it casts, have names of their own.
			Names = ["__tc", "__page", "__resources", "__item", "__data"],
			IsTemplate = true,
			IsControlTemplate = isControlTemplate,
			DataRootExpr = dataRootExpr,
			DataRootType = dataRootType,
			PageExpr = pageExpr,
			// The templated control is parented when its template is applied, so resources above it are reachable.
			ResourceOwners = isControlTemplate ? [new ResourceOwner(dataRootExpr, templateEl) { Given = true }] : [],
			OuterResources = outerResources,
			Outer = outer,
		};
		var rootVar = EmitElement(gen, scope, rootChild);
		if (rootVar is null)
			return null;

		// A DataTemplate's live bindings: a helper made for the element this call builds, holding the item, the page where a
		// path starts there, and the elements it sets, kept with the root so it follows them while the root is in a live
		// tree. A template with no x:DataType holds its item as an object: its live paths start at the page or a static
		// member.
		string? helper = null;
		string? helperPage = null;
		if (scope.TemplateBindings.Count > 0)
		{
			helper = method + "_Bindings";
			helperPage = scope.TemplateBindings.Any(static b => b.Tracked.Any(static p => p.FromPage)) ? gen.PageClass : null;
			var initializers = scope.TemplateBindings.Select(static b => b.TargetVar).Distinct().Select(static v => $"_e_{v} = {v}");
			if (helperPage is not null)
				initializers = initializers.Prepend($"_page = {pageExpr}");
			var bindings = NewName(gen, "__bindings");
			scope.Emit($"var {bindings} = new {helper}({(dataRootType is null ? "__item" : dataRootExpr)}) {{ {string.Join(", ", initializers)} }};");
			scope.Emit($"{bindings}.Initialize();");
			scope.Emit($"global::BinaryVibrance.Vysara.Controls.DataTemplate.SetBindings({rootVar}, {bindings});");
		}

		gen.Methods.AppendLine($"\tprivate static {returnType} {method}({paramDecl})");
		gen.Methods.AppendLine("\t{");
		gen.Methods.Append(body);
		gen.Methods.Append(SourceRecordBlock(scope));
		gen.Methods.AppendLine($"\t\treturn {rootVar};");
		gen.Methods.AppendLine("\t}");
		if (helper is not null)
		{
			gen.Methods.AppendLine();
			gen.Methods.Append(BindingsClass(helper, dataRootType is null ? "object" : Fq(dataRootType), scope.TemplateBindings, template: true, "\t", helperPage));
		}
		return method;
	}

	// A template's object elements, which it builds the first of, skipping design-time and other ignorable markup.
	private static List<XElement> TemplateRoots(XElement templateEl) =>
		templateEl.Elements().Where(e => !e.Name.LocalName.Contains('.') && !IsIgnorable(e, e.Name.Namespace)).ToList();

	// Report what the template element itself carries that it doesn't build: a directive it doesn't take (x:DataType
	// anywhere but a DataTemplate, x:DefaultBindMode, an x:Key where it is no resource, …), any attribute but a
	// ControlTemplate's TargetType, a property element, and text. x:Key and x:DataType are read by the code that keeps or
	// types the template.
	private static void ReportTemplateMarkup(Gen gen, XElement templateEl, bool isControlTemplate, bool isResource)
	{
		foreach (var attr in templateEl.Attributes())
		{
			var ns = attr.Name.Namespace;
			if (attr.IsNamespaceDeclaration || IsIgnorable(templateEl, ns) || IsDirective(gen, templateEl, attr, keyed: isResource)
				|| (isControlTemplate && ns == XNamespace.None && attr.Name.LocalName == "TargetType"))
				continue;
			if (ns != XNamespace.None)
				gen.Report(IgnoredContent, attr, $"attribute '{attr.Name.LocalName}' in XML namespace '{ns.NamespaceName}'");
			else
				gen.Report(OutsideSubset, attr, $"'{attr.Name.LocalName}' on a {templateEl.Name.LocalName}",
					isControlTemplate ? " (a ControlTemplate takes a TargetType)" : "");
		}
		foreach (var child in templateEl.Elements())
		{
			if (child.Name.LocalName.Contains('.') && !IsIgnorable(child, child.Name.Namespace))
				gen.Report(BadPropertyElement, child, child.Name.LocalName);
		}
		ReportText(gen, templateEl, "a template holds the one element it builds");
	}

	// A {TemplateBinding source} wire: the templated control's property flows OneWay into a template part's property.
	private static void EmitTemplateBinding(Gen gen, Scope scope, XAttribute attr, string targetVar, INamedTypeSymbol targetType, IPropertySymbol prop, string sourceProp)
	{
		if (ReportIfCopied(gen, attr, targetType))
			return;

		// Content is a CLR property, not a dependency property: its template binding is the control's own, dropped with the
		// template as the others are.
		if (sourceProp == "Content")
		{
			var host = $"((global::BinaryVibrance.Vysara.Controls.ContentControl){scope.DataRootExpr})";
			scope.Emit($"{host}.RegisterContentTemplateBinding(__v => {targetVar}.{prop.Name} = __v);");
			return;
		}
		// Otherwise the source must be a typed dependency property on the templated control; the push is typed too, so a
		// value-type property reaches the child unboxed.
		if (scope.DataRootType is null || FindDependencyProperty(scope.DataRootType, sourceProp) is not { } dp || DependencyValueType(dp) is not { } sourceType)
		{
			gen.Report(BadPropertyPath, attr, sourceProp,
				$"{scope.DataRootType?.Name ?? "the templated control"} has no dependency property '{sourceProp}Property'");
			return;
		}
		var source = $"{Fq(dp.ContainingType!)}.{dp.Name}";

		// A dependency-property target takes the value on its Template rung, below Local, so a value the app sets on the
		// part wins over the template and the template's next push does not overwrite it.
		if (FindDependencyProperty(targetType, prop.Name) is { } targetDp && DependencyValueType(targetDp) is { } targetValueType)
		{
			var target = $"{Fq(targetDp.ContainingType!)}.{targetDp.Name}";
			scope.Emit(SymbolEqualityComparer.IncludeNullability.Equals(sourceType, targetValueType)
				? $"{scope.DataRootExpr}.RegisterTemplateBinding({source}, {targetVar}, {target});"
				: $"{scope.DataRootExpr}.RegisterTemplateBinding({source}, {targetVar}, {target}, static __v => ({NullableCast(targetValueType)})__v);");
			return;
		}

		// A CLR property has no precedence levels, so the push writes it through its setter.
		scope.Emit($"{scope.DataRootExpr}.RegisterTemplateBinding({source}, __v => {targetVar}.{prop.Name} = ({NullableCast(prop.Type)})__v);");

		// The cast keeps a nullable reference target nullable (a Brush? background), so pushing null is no warning.
		static string NullableCast(ITypeSymbol type) =>
			type is { IsReferenceType: true, NullableAnnotation: NullableAnnotation.Annotated } ? Fq(type) + "?" : Fq(type);
	}

	// --- Resources + Style markup ---

	private static void EmitResources(Gen gen, Scope scope, string ownerVar, XElement propEl)
	{
		// <X.Resources> holds keyed resources, optionally wrapped in an explicit <ResourceDictionary> that may also merge
		// inline dictionaries.
		ReportText(gen, propEl, "it holds resources");
		var items = ObjectChildren(propEl);
		if (items.Count == 1 && items[0].Name.LocalName == "ResourceDictionary")
		{
			ReportDictionaryMarkup(gen, items[0]);
			items = ObjectChildren(items[0]);
		}

		scope.Emit($"{ownerVar}.Resources ??= new global::BinaryVibrance.Vysara.ResourceDictionary();");
		var owner = scope.ResourceOwners.Find(o => o.Expr == ownerVar);
		if (owner is null) // an object with Resources that is no element, and has no FindResource
			scope.ResourceOwners.Add(owner = new ResourceOwner(ownerVar, propEl.Parent!) { OwnDictionary = $"{ownerVar}.Resources", Given = scope.FilledByCode.Contains(ownerVar) });
		owner.Written = true;
		foreach (var resEl in items)
		{
			if (resEl.Name.LocalName != "ResourceDictionary.MergedDictionaries")
			{
				AddEntry($"{ownerVar}.Resources", resEl);
				continue;
			}

			ReportText(gen, resEl, "it holds ResourceDictionary elements");
			// The merged list is rebuilt on every InitializeComponent, so a hot-reload rebuild does not merge twice. Each
			// dictionary joins the list before it is filled, so a style can be BasedOn one declared earlier in it.
			if (scope.MergedOwners.Add(ownerVar))
				scope.Emit($"{ownerVar}.Resources.MergedDictionaries.Clear();");
			foreach (var mergedEl in ObjectChildren(resEl))
			{
				if (mergedEl.Name.LocalName != "ResourceDictionary")
				{
					gen.Report(BadPropertyElement, mergedEl, $"{mergedEl.Name.LocalName} (MergedDictionaries holds ResourceDictionary elements)");
					continue;
				}
				ReportDictionaryMarkup(gen, mergedEl);
				var mergedVar = NewName(gen, "__merged");
				scope.Emit($"var {mergedVar} = new global::BinaryVibrance.Vysara.ResourceDictionary();");
				scope.Emit($"{ownerVar}.Resources.MergedDictionaries.Add({mergedVar});");
				foreach (var entry in ObjectChildren(mergedEl))
					AddEntry(mergedVar, entry);
			}
		}

		// One that couldn't be built counts as added: it is reported itself, so what names it isn't reported too.
		void AddEntry(string dictionaryExpr, XElement resEl)
		{
			EmitResourceEntry(gen, scope, ownerVar, dictionaryExpr, resEl);
			if (resEl.Attribute(X + "Key") is { } key)
				owner.Added.Add(key.Value);
		}
	}

	// One keyed resource into the dictionary `dictionaryExpr`: a Style, a ControlTemplate shared by the controls that name
	// it (Template="{StaticResource Key}"), or any other object, such as a brush shared by the elements that name it with
	// {StaticResource}. A resource lookup made while building it (a BasedOn) starts from `ownerVar`. Data and items-panel
	// templates are set with <X.ItemTemplate> and the like, not kept as resources. A key the dictionary has been given is
	// reported, as WinUI's XAML compiler does, since the later resource would quietly take its place.
	private static void EmitResourceEntry(Gen gen, Scope scope, string ownerVar, string dictionaryExpr, XElement resEl)
	{
		var keyAttr = resEl.Attribute(X + "Key");
		// A style with a TargetType and no key is that type's implicit style, as in WinUI. An x:Name is a style's key there, so
		// one with a name, which EmitStyle reports, is no second implicit style.
		if (keyAttr is null && resEl.Name.LocalName == "Style")
		{
			if (resEl.Attribute(X + "Name") is null && ResolveTypeName(gen, resEl, resEl.Attribute("TargetType")?.Value) is { } styled
				&& !scope.ResourceKeys.Add((dictionaryExpr, null, Fq(styled))))
				gen.Report(OutsideSubset, resEl, $"A second Style for {styled.Name} with no x:Key in one ResourceDictionary", " (each is keyed by its TargetType)");
			if (EmitStyle(gen, scope, ownerVar, resEl) is { } implicitStyle)
				scope.Emit($"{dictionaryExpr}.Add({implicitStyle});");
			return;
		}
		if (keyAttr is null) { gen.Report(BadPropertyElement, resEl, $"{resEl.Name.LocalName} (resource needs an x:Key; only a Style may go without one)"); return; }
		if (resEl.Name.LocalName is "DataTemplate" or "ItemsPanelTemplate") { gen.Report(BadPropertyElement, resEl, resEl.Name.LocalName); return; }
		var key = keyAttr.Value;
		if (!scope.ResourceKeys.Add((dictionaryExpr, key, null)))
			gen.Report(OutsideSubset, keyAttr, $"A second resource with the x:Key '{key}' in one ResourceDictionary", " (each needs a key of its own)");
		var valueVar = resEl.Name.LocalName switch
		{
			"Style" => EmitStyle(gen, scope, ownerVar, resEl),
			"ControlTemplate" => ControlTemplateValue(gen, resEl, gen.Compilation.GetTypeByMetadataName("BinaryVibrance.Vysara.Controls.Control")!, isResource: true),
			_ => EmitElement(gen, scope, resEl, isResource: true),
		};
		if (valueVar is null)
			return;
		scope.Emit($"{dictionaryExpr}.Add({Quote(key)}, {valueVar});");
		scope.KeyedResources.Add(new KeyedResource(ownerVar, dictionaryExpr, key,
			resEl.Name.LocalName == "Style" ? ResolveTypeName(gen, resEl, resEl.Attribute("TargetType")?.Value) : null));
	}

	// Report what a <ResourceDictionary> carries beside its resources: text, any attribute, and a Source, which names a file
	// the dictionary would need at runtime, where an inline-only subset has none.
	private static void ReportDictionaryMarkup(Gen gen, XElement dictionaryEl)
	{
		if (dictionaryEl.Attribute("Source") is { } source)
			gen.Report(BadPropertyElement, source, "ResourceDictionary Source (a dictionary loaded from another file)");
		ReportOtherAttributes(gen, dictionaryEl, " (a ResourceDictionary only holds resources)", "Source");
		ReportText(gen, dictionaryEl, "it holds resources");
	}

	private static string? EmitStyle(Gen gen, Scope scope, string ownerVar, XElement styleEl)
	{
		ReportOtherAttributes(gen, styleEl, " (a Style takes a TargetType, a BasedOn and an x:Key)", "TargetType", "BasedOn", X + "Key");
		var targetType = ResolveTypeName(gen, styleEl, styleEl.Attribute("TargetType")?.Value);
		if (targetType is null) { gen.Report(BadPropertyElement, styleEl, "Style (needs a resolvable TargetType)"); return null; }

		var styleVar = NewName(gen, "__style");
		// BasedOn="{StaticResource Key}" chains a base style, looked up like any {StaticResource} as the dictionary is built.
		var basedOnInit = "";
		if (styleEl.Attribute("BasedOn") is { } basedOn)
		{
			if (IsMarkup(basedOn.Value, out var basedOnInner) && TryParseStaticResource(basedOnInner, out var baseKey))
			{
				if (UnfitBase(gen, scope, targetType, baseKey) is { } unfit)
					gen.Report(InvalidLiteral, basedOn, basedOn.Value.Trim(), "BasedOn", "BinaryVibrance.Vysara.Style", $"a style for {targetType.Name} or a base of it; {unfit}");
				basedOnInit = $" BasedOn = ({ResourceLookup(gen, scope, basedOn, ownerVar, baseKey)}) as global::BinaryVibrance.Vysara.Style,";
			}
			else
				gen.Report(UnsupportedMarkup, basedOn, $"BasedOn=\"{basedOn.Value.Trim()}\" (a base style is named with {{StaticResource Key}})");
		}
		scope.Emit($"var {styleVar} = new global::BinaryVibrance.Vysara.Style {{ TargetType = typeof({Fq(targetType)}),{basedOnInit} }};");
		ReportText(gen, styleEl, "a Style holds Setters");
		var setterCount = 0;
		var set = new HashSet<ISymbol>(SymbolEqualityComparer.Default);

		foreach (var setterEl in ObjectChildren(styleEl))
		{
			if (setterEl.Name.LocalName != "Setter") { gen.Report(BadPropertyElement, setterEl, setterEl.Name.LocalName); continue; }
			if (setterEl.Attribute("Target") is { } target)
			{
				gen.Report(OutsideSubset, target, "'Target' on a style's Setter", " (a style's Setter names its property with Property, as Property=\"Opacity\")");
				continue;
			}
			ReportOtherAttributes(gen, setterEl, " (a style's Setter takes a Property and a Value)", "Property", "Value");
			var propName = setterEl.Attribute("Property")?.Value;
			var valueAttr = setterEl.Attribute("Value");
			if (!TrySetterValueElement(gen, setterEl, out var valueEl))
				continue;
			if (propName is null || (valueAttr is null) == (valueEl is null))
			{
				gen.Report(BadPropertyElement, setterEl, "Setter (needs Property, and Value as an attribute or a <Setter.Value>)");
				continue;
			}
			ReportText(gen, setterEl, "a Setter's value is its Value, or a <Setter.Value>");

			// Resolve Property to the dependency-property static field <TargetType>.<Property>Property, or for "Owner.Prop"
			// (prefixed for the extension or a using: namespace) <Owner>.<Prop>Property, and convert the value for that
			// property's type.
			if (ResolveSetterProperty(gen, setterEl, targetType, propName, out var dpOwner) is not { } setterTarget)
			{
				gen.Report(BadSetterProperty, setterEl.Attribute("Property")!, propName, dpOwner);
				continue;
			}
			var (dp, valueType) = setterTarget;
			// An attached property (Owner.Prop) the style's elements can't take, as on such an element (EmitAttachedProperty).
			if (propName.Contains('.') && AttachedSetter(gen, dp.ContainingType, dp.Name.Substring(0, dp.Name.Length - "Property".Length)) is { } attached
				&& !AttachesToStyled(gen, attached, targetType))
			{
				gen.Report(UnknownProperty, setterEl.Attribute("Property")!, targetType.ToDisplayString(), propName);
				continue;
			}

			// The later of two setters for one property is what the elements would show, as in WinUI, and the first nothing.
			if (!set.Add(dp))
				gen.Report(OutsideSubset, setterEl.Attribute("Property")!, $"Setting {propName} with two Setters of one Style", " (set it once)");

			string? code;
			if (valueEl is not null)
				code = SetterElementValue(gen, scope, valueEl, valueType, propName, dp, targetType);
			else if (!IsMarkup(valueAttr!.Value, out var inner))
				code = ConvertOrReport(gen, valueAttr, valueType, valueAttr.Value, propName, dp);
			else if (!TryMarkupValue(gen, scope, valueAttr, ownerVar, inner, valueType, propName, out code))
			{
				gen.Report(UnsupportedMarkup, valueAttr, valueAttr.Value.Trim());
				continue;
			}
			if (code is null)
				continue;
			scope.Emit($"{styleVar}.Setters.Add(new global::BinaryVibrance.Vysara.Setter {{ Property = {Fq(dp.ContainingType!)}.{dp.Name}, Value = {code} }});");
			RecordSetterSource(gen, scope, setterEl, $"{styleVar}.Setters[{setterCount++}]");
		}
		return styleVar;
	}

	// Why the resource a BasedOn names can't be the base of a style for `targetType`, as in WinUI: it is no style, or a style
	// for a type that isn't `targetType` or a base of it, whose setters may name properties the elements don't have. Null
	// where it can be, or where the markup doesn't show which one the lookup finds: this scope has written no resource with the
	// key, so it is found at run time, if at all, in a dictionary that isn't seen here (above a template, or the
	// application's), or C# may have given another to an element nearer than the one that has it, or to that one's own
	// dictionary, where the markup has it only in one merged into that.
	private static string? UnfitBase(Gen gen, Scope scope, INamedTypeSymbol targetType, string key)
	{
		foreach (var owner in scope.AskedOwners)
		{
			// As ResourceDictionary.TryFind looks: the element's own dictionary, then those merged into it, the last first.
			var held = scope.KeyedResources.Where(r => r.Owner == owner.Expr && r.Key == key).ToList();
			var found = held.LastOrDefault(r => r.Dictionary == $"{owner.Expr}.Resources");
			if (found is null && (owner.Given || scope.FilledByCode.Contains(owner.Expr)))
				return null;
			found ??= held.LastOrDefault();
			if (found is null)
				continue;
			if (found.StyleFor is not { } baseType)
				return $"'{key}' is no style";
			return StyledMayHave(gen, targetType, baseType) ? null : $"'{key}' is for {baseType.Name}";
		}
		return null;
	}

	// A Setter's Property: the dependency-property field it names and the property's value type. "Prop" is looked up on
	// the style's TargetType (with its CLR property giving the type); "Owner.Prop" is looked up on Owner, typed by the
	// field, and is an attached property or one the TargetType has too, whichever class it is named through (Button.Background
	// for a Slider is Control's). Null when it does not resolve, with `owner` naming where it was looked for.
	private static (IFieldSymbol Field, ITypeSymbol ValueType)? ResolveSetterProperty(Gen gen, XElement setterEl, INamedTypeSymbol targetType, string propName, out string owner)
	{
		var dot = propName.LastIndexOf('.');
		if (dot < 0)
		{
			owner = targetType.ToDisplayString();
			// This view's class has what its root's type has too, which its code-behind needn't name as its base (StyledMayHave).
			var type = FindDependencyProperty(targetType, propName) is null && gen.RootType is { IsSealed: false } root
				&& SymbolEqualityComparer.Default.Equals(targetType, gen.PageType) ? root : targetType;
			return FindDependencyProperty(type, propName) is { } field && FindProperty(type, propName) is { } clr
				? (field, clr.Type)
				: null;
		}

		var ownerName = propName.Substring(0, dot);
		var property = propName.Substring(dot + 1);
		var ownerType = ResolveTypeName(gen, setterEl, ownerName);
		owner = ownerType?.ToDisplayString() ?? ownerName;
		if (ownerType is null || FindDependencyProperty(ownerType, property) is not { } named || DependencyValueType(named) is not { } valueType)
			return null;
		if (!IsAttachedProperty(gen, named.ContainingType, property) && !StyledMayHave(gen, targetType, named.ContainingType))
		{
			owner = targetType.ToDisplayString();
			return null;
		}
		return (named, valueType);
	}

	// The <Setter.Value> a Setter holds, a style's or a visual state's, or null where it has none. Anything else in it, a
	// second one included, is reported, and the result is then false: the setter is left at that, since a value it lacks is
	// most likely what was written there without a <Setter.Value>.
	private static bool TrySetterValueElement(Gen gen, XElement setterEl, out XElement? valueEl)
	{
		valueEl = null;
		var ok = true;
		foreach (var child in ObjectChildren(setterEl))
		{
			if (child.Name.LocalName == "Setter.Value" && valueEl is null)
			{
				valueEl = child;
				continue;
			}
			gen.Report(BadPropertyElement, child, $"Setter holding a {child.Name.LocalName} (it takes one Setter.Value)");
			ok = false;
		}
		return ok;
	}

	// <Setter.Value>: text converted for the property, or one object, made once and shared by every element the style
	// applies to; a ControlTemplate is such an object, its factory building a tree for each control, typed by the style's
	// `targetType` unless it names its own. Data and items-panel templates are set with <X.ItemTemplate> and the like.
	private static string? SetterElementValue(Gen gen, Scope scope, XElement valueEl, ITypeSymbol valueType, string propertyName, IFieldSymbol property,
		INamedTypeSymbol targetType)
	{
		var children = ObjectChildren(valueEl);
		var text = TextContent(valueEl);
		if (children.Count == 0 && text is not null)
			return ConvertOrReport(gen, valueEl, valueType, text, propertyName, property);
		if (children.Count == 1 && text is null && children[0].Name.LocalName == "ControlTemplate"
			&& SymbolEqualityComparer.Default.Equals(valueType, gen.Compilation.GetTypeByMetadataName("BinaryVibrance.Vysara.Controls.ControlTemplate")))
			return ControlTemplateValue(gen, children[0], targetType);
		if (children.Count == 1 && text is null && children[0].Name.LocalName is not ("ControlTemplate" or "DataTemplate" or "ItemsPanelTemplate"))
		{
			if (FitsOrNamesNoType(gen, children[0], valueType))
				return EmitElement(gen, scope, children[0]);
			gen.Report(BadPropertyElement, valueEl, $"Setter.Value (takes one value of {propertyName}'s type, {valueType.ToDisplayString()})");
			return null;
		}
		gen.Report(BadPropertyElement, valueEl, "Setter.Value (takes one value or object; a ControlTemplate only for Template, and other templates are set with <X.ItemTemplate> and the like)");
		return null;
	}

	// <Grid.ColumnDefinitions>/<Grid.RowDefinitions> → grid.<collection>.Add(GridLength …) per ColumnDefinition/
	// RowDefinition child, reading its Width/Height as a GridLength, written as an attribute or a property element
	// (<RowDefinition.Height>Auto</RowDefinition.Height>). A definition with neither is "*". Anything else on a definition,
	// its limits among them, is reported, since a definition takes its size alone.
	private static void EmitGridDefinitions(Gen gen, Scope scope, string ownerVar, XElement propEl, string collection)
	{
		var gridLength = gen.Compilation.GetTypeByMetadataName("BinaryVibrance.Vysara.GridLength")!;
		var definition = collection == "RowDefinitions" ? "RowDefinition" : "ColumnDefinition";
		var sizeName = collection == "RowDefinitions" ? "Height" : "Width";
		var sizeElementName = $"{definition}.{sizeName}";
		ReportText(gen, propEl, $"it holds {definition}s");
		foreach (var def in propEl.Elements())
		{
			if (IsIgnorable(def, def.Name.Namespace))
				continue;
			if (def.Name.LocalName != definition)
			{
				gen.Report(OutsideSubset, def, $"<{def.Name.LocalName}> in Grid.{collection}", $" (it holds {definition}s)");
				continue;
			}
			foreach (var attr in def.Attributes())
			{
				if (attr.IsNamespaceDeclaration || IsIgnorable(def, attr.Name.Namespace) || IsDirective(gen, def, attr) || attr.Name.LocalName == sizeName)
					continue;
				gen.Report(OutsideSubset, attr, $"'{attr.Name.LocalName}' on a {definition}", $" (a {definition} takes its {sizeName} alone)");
			}
			var size = def.Attribute(sizeName);
			XElement? sizeEl = null;
			foreach (var child in ObjectChildren(def))
			{
				if (child.Name.LocalName == sizeElementName && size is null && sizeEl is null)
					sizeEl = child;
				else
					gen.Report(OutsideSubset, child, $"<{child.Name.LocalName}> in a {definition}", child.Name.LocalName == sizeElementName
						? $" (its {sizeName} is given already)" : $" (a {definition} takes its {sizeName} alone)");
			}
			ReportText(gen, def, $"write its {sizeName} as an attribute");

			string? code;
			if (size is not null)
				code = ConvertOrReport(gen, size, gridLength, size.Value, sizeName);
			else if (sizeEl is null)
				code = "global::BinaryVibrance.Vysara.GridLength.Star";
			else if (ObjectChildren(sizeEl).Count == 0 && TextContent(sizeEl) is { } text)
				code = ConvertOrReport(gen, sizeEl, gridLength, text, sizeName);
			else
			{
				gen.Report(BadPropertyElement, sizeEl, $"{sizeElementName} (takes a length as text, such as Auto, * or 40)");
				code = null;
			}
			if (code is not null)
				scope.Emit($"{ownerVar}.{collection}.Add({code});");
		}
	}
}
