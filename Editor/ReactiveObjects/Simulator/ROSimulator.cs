#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using nadena.dev.modular_avatar.core.editor.rc.Actions;
using nadena.dev.modular_avatar.core.editor.rc.Graph;
using nadena.dev.modular_avatar.ui;
using nadena.dev.ndmf.localization;
using nadena.dev.ndmf.preview;
using nadena.dev.ndmf.preview.trace;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace nadena.dev.modular_avatar.core.editor.Simulator
{
    internal class ROSimulator : EditorWindow, IHasCustomMenu
    {
        private static bool inAssemblyReload;

        [InitializeOnLoadMethod]
        private static void StaticInit()
        {
            AssemblyReloadEvents.beforeAssemblyReload += () => { inAssemblyReload = true; };
        }
        
        public static PublishedValue<ImmutableDictionary<string, float>?> PropertyOverrides =
            new(null, "ROSimulator.PropertyOverrides");

        public static PublishedValue<ImmutableDictionary<string, ModularAvatarMenuItem?>?> MenuItemOverrides =
            new(null, "ROSimulator.MenuItemOverrides");
        
        internal static string ROOT_PATH = "Packages/nadena.dev.modular-avatar/Editor/ReactiveObjects/Simulator/";
        private static string USS = ROOT_PATH + "ROSimulator.uss";
        private static string UXML = ROOT_PATH + "ROSimulator.uxml";
        private static string EFFECT_GROUP_UXML = ROOT_PATH + "EffectGroup.uxml";

        private ObjectField? _fInspecting;
        private VisualElement? _eDebugInfo;
        private VisualTreeAsset? _effectGroupTemplate;
        private StyleSheet? _uss;

        private ObjectField f_inspecting =>
            _fInspecting ?? throw new InvalidOperationException("ROSimulator UI has not loaded the 'inspecting' field");

        private VisualElement e_debugInfo =>
            _eDebugInfo ??
            throw new InvalidOperationException("ROSimulator UI has not loaded the 'debug-info' element");

        private VisualTreeAsset effectGroupTemplate =>
            _effectGroupTemplate ??
            throw new InvalidOperationException("ROSimulator effect group template is not loaded");

        private StyleSheet uss =>
            _uss ?? throw new InvalidOperationException("ROSimulator stylesheet is not loaded");

        [MenuItem(UnityMenuItems.GameObject_ShowReactionDebugger, false, UnityMenuItems.GameObject_ShowReactionDebuggerOrder)]
        internal static void ShowWindow(MenuCommand command)
        {
            OpenDebugger(command.context as GameObject);
        }

        private void Awake()
        {
            void SetTitle(EditorWindow w)
            {
                w.titleContent = new GUIContent(Localization.L.GetLocalizedString("ro_sim.window.title"));
                if (w is ROSimulator simulator && simulator._fInspecting != null)
                {
                    simulator.RequestRefresh();
                }
            }

            LanguagePrefs.RegisterLanguageChangeCallback(this, SetTitle);
            SetTitle(this);
        }

        public static void OpenDebugger(GameObject? target)
        {
            var window = GetWindow<ROSimulator>();
            if (window.is_enabled && window.locked) return;

            window.locked = target != Selection.activeGameObject;
            
            // avoid racing with initial creation
            if (window._fInspecting == null)
            {
                window.LoadUI();
            }
            
            window.f_inspecting.SetValueWithoutNotify(target);
            window.RefreshUI();
        }
        
        private void OnEnable()
        {
            EditorApplication.delayCall += () =>
            {
                if (this == null) return;
                PropertyOverrides.Value = ImmutableDictionary<string, float>.Empty;
                MenuItemOverrides.Value = ImmutableDictionary<string, ModularAvatarMenuItem?>.Empty;
                EditorApplication.delayCall += LoadUI;
                EditorApplication.update += PeriodicRefresh;
                Selection.selectionChanged += SelectionChanged;
                is_enabled = true;
            };
        }

        private void OnDisable()
        {
            is_enabled = false;
            Selection.selectionChanged -= SelectionChanged;
            EditorApplication.update -= PeriodicRefresh;

            if (!inAssemblyReload)
            {
                PropertyOverrides.Value = null;
                MenuItemOverrides.Value = null;
            }
        }
        
        private void PeriodicRefresh()
        {
            if (_refreshPending)
            {
                RefreshUI();
            }
        }

        private ComputeContext? _lastComputeContext;
        private GameObject? currentSelection;
        private GUIStyle? lockButtonStyle;
        private bool locked, is_enabled;

        private readonly Dictionary<object, bool> foldoutState = new();
        private Button? _btnClear;

        private Button _btn_clear =>
            _btnClear ??
            throw new InvalidOperationException("ROSimulator UI has not loaded the 'clear-overrides' button");

        private bool _refreshPending;

        private void RequestRefresh()
        {
            if (_refreshPending) return;

            _refreshPending = true;

            // For some reason, this seems to get dropped occasionally, resulting in us being wedged with _refreshPending = true.
            // Instead, we'll trigger this from EditorApplication.update...
            // EditorApplication.delayCall += RefreshUI;
        }
        
        private void UpdatePropertyOverride(string prop, bool? enable, float f_val)
        {
            var trace = TraceBuffer.RecordTraceEvent(
                "ROSimulator.UpdatePropertyOverride",
                (ev) => $"Property {ev.Arg0} set to {ev.Arg1}",
                arg0: prop,
                arg1: enable == null ? "null" : enable.Value ? f_val : 0f
            );
            
            using (trace.Scope())
            if (enable == null)
            {
                PropertyOverrides.Value =
                    (PropertyOverrides.Value ?? ImmutableDictionary<string, float>.Empty).Remove(prop);
            } else if (enable.Value)
            {
                PropertyOverrides.Value =
                    (PropertyOverrides.Value ?? ImmutableDictionary<string, float>.Empty).SetItem(prop, f_val);
            }
            else
            {
                PropertyOverrides.Value =
                    (PropertyOverrides.Value ?? ImmutableDictionary<string, float>.Empty).SetItem(prop, 0f);
            }

            RequestRefresh();
        }

        private void UpdateMenuItemOverride(string prop, ModularAvatarMenuItem item, bool? value)
        {
            var trace = TraceBuffer.RecordTraceEvent(
                "ROSimulator.UpdateMenuItemOverride",
                (ev) => $"MenuItem {ev.Arg0} for prop {ev.Arg1} set to {ev.Arg2}",
                arg0: item.gameObject.name,
                arg1: prop,
                arg2: value == null ? "null" : value.Value ? "true" : "false"
            );
            
            using (trace.Scope())
            if (value == null)
            {
                MenuItemOverrides.Value =
                    (MenuItemOverrides.Value ?? ImmutableDictionary<string, ModularAvatarMenuItem?>.Empty).Remove(prop);
            }
            else if (value.Value)
            {
                MenuItemOverrides.Value =
                    (MenuItemOverrides.Value ?? ImmutableDictionary<string, ModularAvatarMenuItem?>.Empty).SetItem(prop,
                        item);
            }
            else
            {
                var menuItemOverrides =
                    MenuItemOverrides.Value ?? ImmutableDictionary<string, ModularAvatarMenuItem?>.Empty;
                if (!menuItemOverrides.TryGetValue(prop, out var existing) || ReferenceEquals(existing, item))
                    MenuItemOverrides.Value = menuItemOverrides.SetItem(prop, null);
            }

            RequestRefresh();
        }
        
        private void ShowButton(Rect rect)
        {
            if (lockButtonStyle == null)
            {
                lockButtonStyle = "IN LockButton";
            }
            
            locked = GUI.Toggle(rect, locked, GUIContent.none, lockButtonStyle);
        }

        void IHasCustomMenu.AddItemsToMenu(GenericMenu menu)
        {
            menu.AddItem(new GUIContent("Lock"), locked, () => locked = !locked);
        }

        void SelectionChanged()
        {
            if (locked) return;
            
            if (currentSelection != Selection.activeGameObject)
            {
                UpdateSelection();
            }
        }

        private void LoadUI()
        {
            var root = rootVisualElement;
            root.Clear();
            root.AddToClassList("rootVisualContent");
            _uss = Required(AssetDatabase.LoadAssetAtPath<StyleSheet>(USS), USS);
            
            root.styleSheets.Add(uss);
            var content = Required(AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UXML), UXML).CloneTree();
            root.Add(content);
           
            Localization.L.LocalizeUIElements(content);

            root.Q<Button>("debug__reload").clickable.clicked += LoadUI;

            _fInspecting = Required(root.Q<ObjectField>("inspecting"), "inspecting");
            f_inspecting.RegisterValueChangedCallback(evt =>
            {
                locked = true;
                UpdateSelection();
            });

            _btnClear = Required(root.Q<Button>("clear-overrides"), "clear-overrides");
            _btn_clear.clickable.clicked += () =>
            {
                PropertyOverrides.Value = ImmutableDictionary<string, float>.Empty;
                MenuItemOverrides.Value = ImmutableDictionary<string, ModularAvatarMenuItem?>.Empty;
                RequestRefresh();
            };

            _eDebugInfo = Required(root.Q<VisualElement>("debug-info"), "debug-info");

            _effectGroupTemplate = Required(AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(EFFECT_GROUP_UXML),
                EFFECT_GROUP_UXML);
            
            UpdateSelection();
        }

        private void UpdateSelection()
        {
            if (_fInspecting == null) return;
            
            currentSelection = locked ? f_inspecting.value as GameObject : Selection.activeGameObject;
            f_inspecting.SetValueWithoutNotify(currentSelection);

            RequestRefresh();
        }

        private void RefreshUI()
        {
            _refreshPending = false;
            
            if (currentSelection == null)
            {
                e_debugInfo.style.display = DisplayStyle.None;
                return;
            }

            var avatar = RuntimeUtil.FindAvatarTransformInParents(currentSelection.transform);
            
            if (avatar == null)
            {
                e_debugInfo.style.display = DisplayStyle.None;
                return;
            }

            // OpenDebugger can run before OnEnable's delayCall initializes these to Empty.
            if (PropertyOverrides.Value == null)
                PropertyOverrides.Value = ImmutableDictionary<string, float>.Empty;
            if (MenuItemOverrides.Value == null)
                MenuItemOverrides.Value = ImmutableDictionary<string, ModularAvatarMenuItem?>.Empty;

            _btn_clear.SetEnabled(PropertyOverrides.Value?.IsEmpty == false || MenuItemOverrides.Value?.IsEmpty == false);
            
            e_debugInfo.style.display = DisplayStyle.Flex;

            _lastComputeContext = new ComputeContext("RO Simulator");
            _lastComputeContext.InvokeOnInvalidate(this, MaybeRefreshUI);
            
            var analysis = new ReactiveObjectAnalyzer(_lastComputeContext);
            analysis.OptimizeShapes = false;
            analysis.ForcePropertyOverrides = PropertyOverrides.Value ?? ImmutableDictionary<string, float>.Empty;
            analysis.ForceMenuItems =
                MenuItemOverrides.Value ?? ImmutableDictionary<string, ModularAvatarMenuItem?>.Empty;
            var result = analysis.Analyze(avatar.gameObject);

            SetThisObjectOverrides(analysis);
            SetOverallActiveHeader(currentSelection, result.InitialActions);
            SetAffectedBy(currentSelection, result.Shapes);
        }
        
        private static void MaybeRefreshUI(ROSimulator self)
        {
            if (self.is_enabled)
            {
                self.RequestRefresh();
            }
        }

        private void SetThisObjectOverrides(ReactiveObjectAnalyzer analysis)
        {
            if (currentSelection == null) return;

            BindOverrideToParameter("this-obj-override", analysis.GetGameObjectStateProperty(currentSelection), 1);
            currentSelection.TryGetComponent<ModularAvatarMenuItem>(out var mami);
            BindOverrideToMenuItem("this-menu-override", mami, analysis);
        }

        private string _menuItemOverrideProperty = "";
        private ModularAvatarMenuItem? _menuItemOverrideTarget;

        private void BindOverrideToMenuItem(string overrideElemName, ModularAvatarMenuItem? mami,
            ReactiveObjectAnalyzer analysis)
        {
            var elem = e_debugInfo.Q<VisualElement>(overrideElemName);
            var soc = elem.Q<StateOverrideController>();

            if (mami == null)
            {
                elem.style.display = DisplayStyle.None;
                return;
            }

            var prop = ParameterAssignerPass.AssignMenuItemParameter(mami, forceSimulation: true)?.Parameter;
            if (prop != null) prop = analysis.ResolvePreviewParameterName(mami, prop);
            if (prop == null)
            {
                elem.style.display = DisplayStyle.None;
                return;
            }

            elem.style.display = DisplayStyle.Flex;

            if ((MenuItemOverrides.Value ?? ImmutableDictionary<string, ModularAvatarMenuItem?>.Empty).TryGetValue(prop,
                    out var overrideValue))
                soc.SetWithoutNotify(ReferenceEquals(mami, overrideValue));
            else
                soc.SetWithoutNotify(null);

            // Avoid multiple registration of the same delegate here by reusing the same delegate instead of binding
            // these properties in a closure
            _menuItemOverrideProperty = prop;
            _menuItemOverrideTarget = mami;
            soc.OnStateOverrideChanged = MenuItemOverrideChanged;
        }

        private void MenuItemOverrideChanged(bool? obj)
        {
            if (_menuItemOverrideTarget == null) return;
            UpdateMenuItemOverride(_menuItemOverrideProperty, _menuItemOverrideTarget, obj);
        }

        private string _propertyOverrideProperty = "";
        private float _propertyOverrideTargetValue;

        private void BindOverrideToParameter(string overrideElemName, string? property, float targetValue)
        {
            var elem = e_debugInfo.Q<VisualElement>(overrideElemName);
            var soc = elem.Q<StateOverrideController>();

            if (property == null)
            {
                elem.style.display = DisplayStyle.None;
                return;
            }
            elem.style.display = DisplayStyle.Flex;

            if ((PropertyOverrides.Value ?? ImmutableDictionary<string, float>.Empty).TryGetValue(property,
                    out var overrideValue))
            {
                soc.SetWithoutNotify(Mathf.Approximately(overrideValue, targetValue));
            }
            else
            {
                soc.SetWithoutNotify(null);
            }

            _propertyOverrideProperty = property;
            _propertyOverrideTargetValue = targetValue;
            soc.OnStateOverrideChanged = OnParameterOverrideChanged;
        }

        private void OnParameterOverrideChanged(bool? state)
        {
            UpdatePropertyOverride(_propertyOverrideProperty, state, _propertyOverrideTargetValue);
        }

        private void SetAffectedBy(GameObject gameObject, Dictionary<object, AnimatedProperty> shapes)
        {
            var effect_list = e_debugInfo.Q<ScrollView>("effect-list");
            effect_list.Clear();

            var orderedShapes = shapes.Values
                .Where(s => AffectedBy(s.TargetKey, gameObject))
                .OrderBy(s => s.TargetKey is ObjectActiveTarget ? 0 : 1)
                .ThenBy(s => s.TargetKey.ToString());
            
            foreach (var shape in orderedShapes)
            {
                var targetKey = shape.TargetKey;
                var propInfo = shape;

                var propGroup = new Foldout();
                propGroup.text = DescribeTarget(targetKey);
                var foldoutStateKey = targetKey;
                propGroup.RegisterValueChangedCallback(evt =>
                {
                    foldoutState[foldoutStateKey] = evt.newValue;
                    if (evt.newValue)
                    {
                        propGroup.AddToClassList("foldout-open");
                    }
                    else
                    {
                        propGroup.RemoveFromClassList("foldout-open");
                    }
                });
                if (shape.TargetKey is ObjectActiveTarget)
                {
                    propGroup.text = "Active State";
                    propGroup.value = true;
                }
                else
                {
                    propGroup.value = false;
                }
                effect_list.Add(propGroup);
                if (foldoutState.TryGetValue(foldoutStateKey, out var state))
                {
                    propGroup.value = state;
                }
                if (propGroup.value)
                {
                    propGroup.AddToClassList("foldout-open");
                }
                else
                {
                    propGroup.RemoveFromClassList("foldout-open");
                }

                foreach (var reactionRule in propInfo.actionGroups)
                {
                    if (reactionRule.ControllingObject == null) continue;
                    
                    var effectGroup = effectGroupTemplate.CloneTree();
                    propGroup.Add(effectGroup);
                    effectGroup.styleSheets.Add(uss);
                    
                    if (reactionRule.InitiallyActive)
                    {
                        effectGroup.AddToClassList("st-active");
                    }

                    var source = effectGroup.Q<ObjectField>("effect__source");
                    source.SetEnabled(false);
                    source.SetValueWithoutNotify(reactionRule.ControllingObject);
                    
                    var conditions = effectGroup.Q<VisualElement>("controlling-conditions");
                    BuildRuleConditionBlock(conditions, reactionRule);
                    
                    // For our TextFields, we want to localize the label, not the text, so we'll do this manually...
                    foreach (var field in effectGroup.Query<VisualElement>(classes:"ndmf-tr-label").ToList())
                    {
                        var labelProp = field.GetType().GetProperty("label");
                        var tooltipProp = field.GetType().GetProperty("tooltip");

                        if (labelProp == null) continue;
                        
                        var key = labelProp.GetValue(field) as string;
                        Action<VisualElement> relocalize = f2 =>
                        {
                            labelProp.SetValue(f2, Localization.L.GetLocalizedString(key));
                            tooltipProp?.SetValue(f2, Localization.L.GetLocalizedString(key + ".tooltip"));
                        };

                        relocalize(field);
                        LanguagePrefs.RegisterLanguageChangeCallback(field, relocalize);
                        
                        field.RemoveFromClassList("ndmf-tr-label");
                    }
                    
                    // Localize once we've built the condition blocks as they contain dynamically created translated
                    // strings.
                    Localization.L.LocalizeUIElements(effectGroup);
                    
                    var f_target_component = effectGroup.Q<ObjectField>("effect__target");
                    var f_property = effectGroup.Q<TextField>("effect__prop");
                    var f_set_active = effectGroup.Q<VisualElement>("effect__set-active");
                    var f_set_inactive = effectGroup.Q<VisualElement>("effect__set-inactive");
                    var f_value = effectGroup.Q<FloatField>("effect__value");
                    var f_material = effectGroup.Q<ObjectField>("effect__material");
                    var f_delete = effectGroup.Q<TextField>("effect__deleted");
                    
                    f_target_component.style.display = DisplayStyle.None;
                    f_target_component.SetEnabled(false);
                    f_property.style.display = DisplayStyle.None;
                    f_property.SetEnabled(false);
                    f_set_active.style.display = DisplayStyle.None;
                    f_set_inactive.style.display = DisplayStyle.None;
                    f_value.style.display = DisplayStyle.None;
                    f_value.SetEnabled(false);
                    f_material.style.display = DisplayStyle.None;
                    f_material.SetEnabled(false);
                    f_delete.style.display = DisplayStyle.None;
                    f_delete.SetEnabled(false);

                    switch (reactionRule.Action)
                    {
                        case DriveActiveState active:
                            f_target_component.SetValueWithoutNotify(active.Target);
                            f_target_component.style.display = DisplayStyle.Flex;
                            if (active.Active)
                            {
                                f_set_active.style.display = DisplayStyle.Flex;
                            }
                            else
                            {
                                f_set_inactive.style.display = DisplayStyle.Flex;
                            }

                            break;

                        case SetShapeKey setShape:
                            f_target_component.SetValueWithoutNotify(setShape.Renderer);
                            f_target_component.style.display = DisplayStyle.Flex;
                            f_property.value = DescribeShapeKey(setShape.ShapeName);
                            f_property.style.display = DisplayStyle.Flex;
                            f_value.SetValueWithoutNotify(setShape.Value);
                            f_value.style.display = DisplayStyle.Flex;
                            break;

                        case SetMaterial material:
                            f_target_component.SetValueWithoutNotify(material.Renderer);
                            f_target_component.style.display = DisplayStyle.Flex;
                            f_property.value = DescribeMaterialSlot(material.MaterialIndex);
                            f_property.style.display = DisplayStyle.Flex;
                            f_material.SetValueWithoutNotify(material.Material);
                            f_material.style.display = DisplayStyle.Flex;
                            break;

                        case HideMeshSection hide:
                            f_target_component.SetValueWithoutNotify(hide.Target.Renderer);
                            f_target_component.style.display = DisplayStyle.Flex;
                            if (hide.ShouldHide)
                            {
                                f_delete.value = hide.Selector?.ToString();
                                f_delete.style.display = DisplayStyle.Flex;
                            }

                            break;

                        case ReactiveMoveAction move:
                            f_target_component.SetValueWithoutNotify(move.ToMove);
                            f_target_component.style.display = DisplayStyle.Flex;
                            f_property.value = move.FixToWorld
                                ? Localization.L.GetLocalizedString("ro_sim.effect.reactive_move.fixed_to_world")
                                : string.Format(
                                    Localization.L.GetLocalizedString("ro_sim.effect.reactive_move.destination"),
                                    move.WhereTo != null ? move.WhereTo.name : "(missing destination)"
                                );
                            f_property.style.display = DisplayStyle.Flex;
                            break;

                        case NullAction:
                            var target = TargetObject(targetKey);
                            if (target != null)
                            {
                                f_target_component.SetValueWithoutNotify(target);
                                f_target_component.style.display = DisplayStyle.Flex;
                            }

                            break;
                    }
                }
            }
        }

        private static string DescribeTarget(object targetKey)
        {
            return targetKey switch
            {
                ShapeKeyTarget target => DescribeShapeKey(target.ShapeName),
                MaterialSlotTarget target => DescribeMaterialSlot(target.MaterialIndex),
                _ => targetKey.ToString()
            };
        }

        private static string DescribeShapeKey(string shapeName)
        {
            return string.Format(Localization.L.GetLocalizedString("ro_sim.effect.shape_key"), shapeName);
        }

        private static string DescribeMaterialSlot(int materialIndex)
        {
            return string.Format(Localization.L.GetLocalizedString("ro_sim.effect.material_slot"), materialIndex);
        }

        private static bool AffectedBy(object targetKey, GameObject gameObject)
        {
            return TargetObject(targetKey) switch
            {
                GameObject target => target == gameObject,
                Component target => target.gameObject == gameObject,
                _ => false
            };
        }

        private static Object? TargetObject(object targetKey)
        {
            return targetKey switch
            {
                ShapeKeyTarget target => target.Renderer,
                MaterialSlotTarget target => target.Renderer,
                MeshSectionTarget target => target.Renderer,
                ObjectActiveTarget target => target.Target,
                ReactiveMoveTarget target => target.ToMove,
                _ => null
            };
        }

        private void BuildRuleConditionBlock(VisualElement conditions, ReactionRule rule)
        {
            if (rule.Inverted)
            {
                conditions.AddToClassList("rule-inverted");
            }

            foreach (var condition in rule.ControllingConditions)
            {
                var conditionElem = new VisualElement();
                conditions.Add(conditionElem);
                conditionElem.AddToClassList("controlling-condition");

                var soc = new StateOverrideController();
                conditionElem.Add(soc);

                var prop = condition.Parameter;
                if ((PropertyOverrides.Value ?? ImmutableDictionary<string, float>.Empty).TryGetValue(prop,
                        out var overrideValue))
                {
                    soc.SetWithoutNotify(condition, overrideValue);
                }

                float targetValue;

                if (!float.IsFinite(condition.ParameterValueHi))
                {
                    targetValue = Mathf.Round(condition.ParameterValueLo + 0.5f);
                } else if (!float.IsFinite(condition.ParameterValueLo))
                {
                    targetValue = Mathf.Round(condition.ParameterValueHi - 0.5f);
                }
                else
                {
                    targetValue = Mathf.Round((condition.ParameterValueLo + condition.ParameterValueHi) / 2);
                }

                if (condition.DebugReference is ModularAvatarMenuItem mami)
                {
                    bool? menuOverride = null;

                    if ((MenuItemOverrides.Value ?? ImmutableDictionary<string, ModularAvatarMenuItem?>.Empty)
                        .TryGetValue(prop, out var target))
                    {
                        menuOverride = ReferenceEquals(mami, target);
                        soc.SetWithoutNotify(menuOverride);
                    }

                    soc.OnStateOverrideChanged = value => { UpdateMenuItemOverride(prop, mami, value); };
                }
                else
                {
                    soc.OnStateOverrideChanged = value => UpdatePropertyOverride(prop, value, targetValue);
                }

                var active = condition.InitiallyActive;
                var active_label = active ? "active" : "inactive";
                active_label = "ro_sim.state." + active_label;
                var active_classname = active ? "source-active" : "source-inactive";

                switch (condition.DebugReference)
                {
                    case GameObject go:
                    {
                        var controller = new ObjectField(active_label);
                        controller.SetEnabled(false);
                        controller.SetValueWithoutNotify(go);
                        controller.AddToClassList(active_classname);
                        controller.AddToClassList("ndmf-tr");
                        conditionElem.Add(controller);
                        break;
                    }
                    case Component c:
                    {
                        var controller = new ObjectField(active_label);
                        controller.SetEnabled(false);
                        controller.SetValueWithoutNotify(c);
                        controller.AddToClassList(active_classname);
                        controller.AddToClassList("ndmf-tr");
                        conditionElem.Add(controller);
                        break;
                    }
                    default:
                    {
                        var controller = new TextField(active_label);
                        controller.SetEnabled(false);
                        controller.value = condition.DebugReference?.ToString() ?? "";
                        controller.AddToClassList(active_classname);
                        controller.AddToClassList("ndmf-tr");
                        conditionElem.Add(controller);
                        break;
                    }
                }
            }
        }

        private void SetOverallActiveHeader(GameObject obj, Dictionary<object, IAction> initialActions)
        {
            var activeState = obj.activeInHierarchy;
            if (initialActions.TryGetValue(new ObjectActiveTarget(obj), out var initialAction) &&
                initialAction is DriveActiveState active)
            {
                activeState = active.Active;
            }
            var ve_active = e_debugInfo.Q<VisualElement>("state-enabled");
            var ve_inactive = e_debugInfo.Q<VisualElement>("state-disabled");
            
            ve_active.style.display = activeState ? DisplayStyle.Flex : DisplayStyle.None;
            ve_inactive.style.display = activeState ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private static T Required<T>(T? value, string name) where T : class
        {
            return value ??
                   throw new InvalidOperationException(
                       $"ROSimulator required UI asset or element '{name}' was not found");
        }
    }
}
