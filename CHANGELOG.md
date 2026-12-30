# Changelog

All notable changes to this project will be documented in this file.
Changes between prerelease versions will be documented in `CHANGELOG-PRERELEASE.md` instead.

[日本語版はこちらです。](CHANGELOG-jp.md)

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

### Fixed
- [#2272] Fixed a Unity warning about dots in state names when building Reactive Components.

### Changed
- [#2288] `MA Visible Head Accessory` can now be used on bones in the middle of a PhysBone chain

### Removed

### Security

### Deprecated

## [1.20.2] - [2026-12-27]

### Fixed
- [#2285] Poor performance adding/removing merge armature components in some cases

## [1.20.1] - [2026-12-17]

### Fixed
- [#2273] Fixed Scene view previews failing when an avatar has no usable `MA Blendshape Sync` bindings or no skinned meshes for `MA Scale Adjuster`.

## [1.20.0] - [2026-12-16]

### Added
- [#2252] Added `MA Native Facial Tracking`, which allows for configuring the VRChat native facial tracking system

### Fixed
- [#2245] Fixed `VRC Raycast`'s Root Transform becoming missing when it references a Humanoid bone merged by `MA Merge Armature`
- [#2261] Fixed parameter introspection missing explicitly named `MA Menu Item` parameters when the menu item controls no
  reactive components.
- [#2263] Fixed a source of log spam on Unity 6000
- [#2266] Fixed some `Mesh Cutter` jobs not being Burst compiled, which also caused warnings to be logged
- [#2267] Fixed `MA Visible Head Accessory` generating an excessive number of transforms on the same VRCHeadChop.
- [#2270] Fixed `MA Blendshape Sync` not updating its preview in response to other nondestructive previews (eg `MA Shape Changer`)

### Changed
- [#2261] With VRCSDK 3.11.0-beta.1 or newer, `MA Menu Item` can now use the minimum bits required for created parameters.

### Removed
- [#2260] Removed `Sync Parameter Sequence` component functionality when VRCSDK 3.11.0 or newer is present; with these
SDK versions, VRChat handles parameter syncing by name, so this is no longer necessary.

## [1.19.5] - [2026-12-10]

### Changed
- [#2259] Reverted some `MA Menu Item` behavior to its pre-1.19.x state.
  - `MA Menu Item`s which are bound to parameters defined in another `MA Parameters` component or `Expression Parameters`
     asset, where that parameter is a boolean parameter, will ignore their Is Default, set a menu item value of 1, and
     use the MA Parameters default value. This roughly matches 1.18.x behavior.
  - `MA Menu Items` bound to float parameters will continue to use post-1.19.x behavior, where we consider the Is Default
    state of the menu item.

## [1.19.4] - [2026-12-08]

### Fixed
- [#2257] Fixed manual-value `MA Menu Item` controls changing an `MA Parameters` default when no control for the parameter uses Auto Value.

## [1.19.3] - [2026-12-02]

### Fixed
- [#2242] Fixed reactive component effects remaining applied after all Object Toggles controlling its GameObject were turned off.

## [1.19.2] - [2026-11-29]

### Fixed
- [#2238] Fix a missing parameter error when all reactive component actions have a static state

### Changed
- [#2236] Reactive Components are now implemented using independent layers again, instead of complex blendtree structures.
- [#2240] `MA Reactive Move` now uses VRChat's native constraint smoothing for timed moves on SDK 3.10.6 and later.

## [1.19.1] - [2026-11-25]

### Added
- [#2227] Added debug feature to dump Reactive Component structure

### Fixed
- [#2229] Fixed an issue which could result in pathologicaly poor performance for Reactive Component animators.
- [#2131] Fixed an `ArgumentException: negative length` that could prevent `MA Move Independently` and `MA Scale Adjuster` previews from updating.

## [1.19.0] - [2026-11-18]

### Added
- [#2204] Added a warning to the package export dialog when running a prerelease version that might contain new serialized data.
- [#2146] Added `MA Reactive Move`, which conditionally matches an object's world position, rotation, and scale to another object.
- [#2188] Support "Advanced option" of ExpressionsParameter in `MA Parameters`
- [#2189] Added support for advanced parameters on contact receivers via the MA Parameters prefix mechanism
- [#2192] Added automatic animator parameter renaming to `MA Rename Collision Tags` for collision tag parameters
- [#2219] Added a warning when `MA Menu Item` would override expression parameters defaults

### Fixed
- [#2218] Fixed a disabled `MA Menu Installer` still installing its menu.
- [#2217] Fixed `MA Parameters` losing an explicit default when an implicit declaration of the same parameter was encountered first on a sibling object.
- [#2209] Fixed issues where `MA Menu Item` in Auto Value mode would not set the correct default state when the parameter was defined
  in VRC Expression Parameters.
- [#2209] Fixed Reactive Component previews ignoring parameter-provider defaults and hierarchy-specific parameter names.
- [#2182] Fixed incorrect non-animated states for Reactive Components sharing a menu parameter when a non-default menu item was processed first.
- [#2149] Fixed incorrect label for traditional Chinese language in the language switcher
- [#2153] Removed unnecessary logs displayed when adding the `MA PhysBone Blocker` component
- [#2171] Fixed issue where `Vertex Filter - By Mask` broke with 3+-dimension UV channels
- [#2175] `Mesh Cutter` and `Shape Changer` (delete mode) had no effect on VRChat when driven by a condition
- [#2156] Fixed an issue where the position of child objects was not updated when pasting a value for `MA Scale Adjuster` in the Inspector
- [#2219] Fixed some cases where parameter introspection APIs would not have the correct default value

### Changed
- [#2204] The version warning logic will now record the prior minor version as the minimum required, when running on a `x.y.0-prerelease` prerelease version.
- [#2189] VRC Contact Receivers will now have their parameters renamed based on either a prefix or non-prefix parameter
  rename entry.
- [#2189] PhysBone prefix parameters will rename the parameter of the same name, as well as ones prefixed by that prefix.
- [#2095] Reworked Reactive Components to use blend trees, improving animator performance and fixing issues where different
  RCs might respond at different times to the same trigger.
  - Compatibility note: Reactive Component response timing may be slightly different from prior versions.
  - Compatibility note: Modular Avatar no longer supports co-existence with VRCFury versions older than 1.1373.
    Update VRCFury before upgrading Modular Avatar.
- [#2180] `MA Global Collider` now takes advantage of VRChat Physbone colliders with global collision before resorting to finger theft.

### Removed
- [#2146] Removed `UnityObjectIDHelper` from Modular Avatar's public API. This API was exposed accidentally, and caused
frequent extension method conflicts; use the NDMF-exported version instead.

## [1.18.7] - [2026-09-01]

### Fixed
- [#2112] Mesh Cutter previews show incorrect results when used in combination with Shape Changer
- [#2113] Fixed NaNimation unnecessarily duplicating vertices when all primitives are selected.
- [#2115] Reactive components might have the wrong non-animated state when their parameter's default is controlled
  by an expressions parameters asset or `MA Parameters` component.

## [1.18.6] - [2026-08-30]

### Fixed
- [#2110] Reactive component previews did not respond reliably to object active states

## [1.18.5] - [2026-08-30]

### Fixed
- [#2107] Floor adjuster would break when used on an avatar where non-critical humanoid bone references are broken
  (e.g. with Secret Talk System)

## [1.18.4] - [2026-08-29]

### Added
- [#2015] Experimental support for Unity 6.1~6.7
  - [#2106] Fixed MeshLOD handling in Mesh Cutter for Unity 6.2+

### Fixed
- [#2103] Fixed Modular Avatar editor actions that could not be undone or whose prefab-instance changes were not saved.
- [#2103] Minor fixes for `MA Blendshape Sync`:
  - Fixed build errors when a local or referenced renderer has no mesh.
  - Fixed editor preview errors when a binding has no reference mesh, allowing other valid bindings to continue updating.
- [#2103] Fixed `MA Mesh Cutter` failing to build avatars that contain an empty mesh.
- [#2103] Fixed avatar builds failing when an `MA Material Setter` contains a negative material slot index.
- [#2103] Fixed `MA Shape Changer` and `MA Mesh Cutter` previews not updating after the target renderer's mesh is assigned or changed.
- [#2103] Fixed `Sync Parameter Sequence` using settings from a previously built avatar when performing manual bake operations.

## [1.18.3] - [2026-08-21]

### Fixed
- [#2100] Fixed mesh distortion when Mesh Cutter or Shape Changer is applied to a body and outfit with different scales.
- [#2097] Improved BlendShape Sync Animation compatibility with tools depending on pre-1.18 behavior
- [#2102] Fixed an issue where Mesh Cutter or Shape Changer might not be applied correctly in play mode

## [1.18.2] - [2026-08-18]

### Fixed
- [#2090] Compile error with VRCSDK 3.7.0

## [1.18.1] - [2026-08-03]

### Fixed
- [#2079] Fixed a `NullReferenceException` when opening the Reaction Debugger before its override state was initialized
- [#2077] Improved performance of `Scale Adjuster` previews

## [1.18.0] - [2026-08-02]

### Added
- [#2060] Added a warning when opening assets in older versions of Modular Avatar than they were created with
  - Note that this will only have an effect for assets created in 1.19.x+ and used in 1.18.x (or newer). Older versions
    are missing the detection logic and cannot show the warning.
- [#2062] Added `MA Move To`
- [#2051] Added `MA Outfit Root` to mark the base of outfits
  - [#2051] Added a feature to copy `MA Scale Adjuster` values from the base avatar to the outfit, accessible via
    `MA Outfit Root` or `MA Merge Armature` component inspectors.
- [#1987] Added support for remapping blendshapes using a curve in `MA Blendshape Sync`
- [#2031] Added `Vertex Filter - By UV Tile`
- [#2032] Added support for selecting alternate UV channels in `Vertex Filter - By Mask`
- [#2005] Added support for selecting triangles when all vertices match, or based on the triangle centroid in vertex filters 
- [#2029] Added warnings to `Sync Parameter Sequence` to detect potential misconfigurations
- [#2006] Add a debug logging feature for Sync Parameter Sequence
- [#2028] Added a fatal build error when automatic Int parameter values would exceed the VRChat 0-255 range, instead of silently assigning out-of-range values.
- [#2054] Add support for multi-object editing to the `MA Merge Motion` inspector

### Fixed
- [#2007] Improved compatibility with Unity 6000.0
- [#2025] Fixed reactive `IsConstantActive` analysis for inverted constant conditions
- [#2024] Fixed an issue where `Merge Armature` could lose track of some in-use armature slots after memory defragmentation, potentially causing incorrect transform updates
- [#2023] Fixed a potential exception in `ModularAvatarMergeArmature.MapBone` when merge targets are missing
- [#1947] Fixed an issue where the scale adjuster preview would not update properly when objects move a small distance.
- [#1994] Improved performance of `Mesh Cutter` previews and builds
- [#1922] Fixed an issue where the avatar's original first FX layer would be disabled in MMD worlds when reactive
  components (or other layers merged in front of it) were present
- [#2000] Fixed incorrect remap curve calculation in `MA Blendshape Sync`
- [#2019] Fixed incorrect mesh processing in `Visible Head Accessory`
- [#2017] Fixed potential exception in reactive component processing
- [#2026] Fixed `MA Blendshape Sync` editor preview stopping early when one binding's target mesh is missing
- [#2027] Fixed a division-by-zero in mesh retargeting when the new root bone has a zero-scale axis
- [#2027] Fixed an off-by-one error in reactive object constant analysis that could leave dead condition groups unreduced
- [#2028] Minor fixes for the `MA Merge Armature` edit-mode pose sync logic:
  - Fixed a null reference exception when a merge armature component was disabled before the armature lock controller finished initializing.
  - Fixed an issue that could result in suboptimal memory usage.
- [#2028] Fixed issue in `MA Bone Proxy` that could result in elevated CPU usage in edit mode
- [#2053] Improved reliability of `Scale Adjuster` and `Mesh Cutter` previews

### Changed
- [#1980] Adjusted preview logic for Mesh Deleter to improve compatibility with other plugins.

## [1.17.1] - [2026-05-14]

### Changed
- [#1981] Adjusted execution order of `Floor Adjuster` to be after TexTransTool and some other pre-existing NDMF plugins.

## [1.17.0] - [2026-05-11]

### Added
- [#1941] Added `MA Floor Adjuster`
- [#1932] Patched a VRCSDK bug which caused the expressions menu editor to hang
- [#1924] Added a watchdog to limit time spent in menu GUI rendering to help diagnose an issue
- [#1915] Added `Match scale` option to `MA Bone Proxy`
- [#1919] Added multi-select support for blendshape picker window (Shape Changer, Blendshape Sync, VF By Shape)
- [#1974] Added support for `VRCRaycast` components and parameters in `MA Parameters`

### Fixed
- [#1936] Fixed `EditorGUI.showMixedValue` not being reset after use in inspector GUIs, which could affect other editor extensions
- [#1926] Revisions to the Japanese FAQ page
- [#1921] Fixed additional false positives in the non-constant curve check
- [#1973] Fixed an issue causing compilation errors when importing into World Project

### Changed
- [#1939] The "non-constant curves" warning now appears only on the `Merge Motion` inspector UI, instead of as part of the build report.

## [1.16.2] - [2026-02-11]

### Fixed
- [#1916] Fixed an issue where a `Skinned Mesh Renderer` under a `Mesh Settings` with no bone weights would potentially
  end up in the wrong position.
- [#1920] Fixed false positives in the non-constant curve check

## [1.16.1] - [2026-02-09]

### Added
- [#1888] Adjusted the Move Independently UI to make it easier to select entire hierarchies of objects to move together.

- [#1903] Added a warning when `MA Merge Motion` is used to merge an animation clip with non-constant curves

### Fixed

- [#1909] `Bone Proxy` would break the build when placed under a `MA Merge Armature` component (fixes a regression in
  1.16.0).
- [#1879] `Blendshape Sync` would not work properly when the source object was replaced by a `MA Replace Object` component.
- [#1882] When replacing entire animators, the default values of the parameters of the original animator would be used, instead of the replacement animator. 
- [#1904] Fixed performance issues with `MA Scale Adjuster` previews

### Changed
- [#1880] Set the `Match Avatar Write Defaults` setting to ON by default in `MA Merge Animator`

## [1.16.0] - [2026-02-04]

### Added
- [#1860] `MA Bone Proxy` now supports selecting another bone proxy or `MA Merge Armature` (or their children) as a
  target
- Added "Pinky1.L", "Pinky2.L", "Pinky3.L" and "Pinky1.R", "Pinky2.R", "Pinky3.R" as aliases for little finger bones
  in the heuristic bone mapper

### Fixed
- [#1851] Fixed various issues in MMD worlds
  - [#1850] Reactive components did not work properly in MMD worlds
  - Motions merged via "Merge Blend Tree" or "Merge Motion" would not work properly in MMD worlds
  - `MA MMD Layer Control` would not have correct behavior for the first layer when explicitly opting in to MMD world behavior
- [#1845] Bone Proxy on inactive GameObjects may not work as expected.
- [#1856] Blendshape Sync wouldn't work when the source object was underneath a Bone Proxy or Merge Armature.
- [#1859] Fixed an exception that could occur with certain unusual mesh configurations.
- [#1862] Improved performance of the `MA Menu Item` inspector UI
- [#1874] Mesh Cutter did not work properly when used on armatures with a scale other than 1.
- [#1872] `Visible Head Accessory` would break when there are skinned mesh renderers with a null mesh

### Changed
- [#1829] `Sync Parameter Sequence` will now automatically store parameters under the Unity Library; an expressions
  parameter asset is no longer required.
  - Sync Parameter Sequence now also enforces that all platforms have the same parameter contents, and syncs only from
    primary to secondary platforms.
- [#1829] Suppress the TextMeshPro asset postprocessor. This improves build and platform change times in large projects.

## [1.15.1] - [2025-12-06]

### Fixed
- [#1826] Fixed an issue where `MA Menu Item`s whose parameter is defined in a `MA Parameters` component could end up
  with a value of zero.
- [#1828] Fixed an issue where using `MA Scale Adjuster` on a non-humanoid avatar would result in a build error.

## [1.15.0] - [2025-12-03]

### Added
- Added `MA Fit Preview`, a new feature which allows you to pose a copy of your avatar, with physbones moving in edit mode.
  - You can adjust constraint and physbone settings, and have them reflected in the preview copy in real time.
- [#1786] Implement `MA Global Collider`
  - This feature was contributed by @ZenithVal!
- [#1769] Added warning when VRCFury version < 1.1250.0 is present with Mesh Cutter or Shape Changer delete mode components, as these combinations are incompatible.
- [#1804] Added support for the `IsAnimatorEnabled` VRChat built-in parameter

### Fixed
- [#1791] `World Fixed Object` would double the scale of objects it's attached to
- [#1778] `Vertex Filter - By Axis` would leave the transform handle disabled when switching away from the object while
  in edit mode.
- [#1799] `Convert Constraints` would fail to fix animations if a constraint was replaced by `Replace Object` 
- [#1808] Improved performance of preview logic, particularly when there are a very large number of disabled avatars
- [#1812] `Scale Adjuster` can now adjust the length of humanoid bones
- [#1818] Fixed compile errors when VRCSDK is not present in the project
- [#1823] Reaction Debugger may throw `MissingReferenceException`

### Changed
- [#1784] Removed dependency on `com.vrchat.avatars`
- [#1776] Mesh Cutter components parented underneath their target mesh, will ignore that mesh and its parents when
  considering
  whether they are constant-on.
    - This improves performance, and improves compatibility with non-VRChat platforms.
- [#1815] Modular Avatar will no longer garbage collect unused objects when they are referenced by an animation

## [1.14.3] - [2025-09-18]

### Fixed
- [#1767] Fixed an issue where, when closing the `Vertex Filter by Axis` inspector in edit mode, the normal tool handle
would remain invisible.
- [#1766] `Vertex Filter By Axis` would show incorrect results in preview, when the avatar or renderer had a non-default scale or
otherwise modified transform.

## [1.14.2] - [2025-09-17]

### Fixed
- [#1765] Fixed an issue where, when adjusting parameter types to Float, some parameter drivers might not behave as expected.

## [1.14.1] - [2025-09-15]

### Fixed

- [#1761] Certain generic avatars failed to upload

## [1.14.0] - [2025-09-13]

### Added
- [#1667] Implement `Mesh Cutter` - a component which can be used to delete or toggle portions of a mesh.
    - Implement vertex filters `By Bone`, `By Blendshape`, By Axis` and (#1651) `By Mask`
- [#1697] Exposed `ModularAvatarMergeArmature.GetBonesMapping` API
- [#1601] Add warning when using MA MMD Layer Control with layers that have WriteDefaults OFF states

### Fixed
- [#1675] MMD Layer Control did not work to opt-in a layer when that layer became layer #0
- [#1670] Fixed an issue where generated meshes might not be registered in ObjectRegistry in some cases
- [#1704] An exception could occur when deleting vertices in a mesh with a 16-bit index format
- [#1713] Fixed an issue where certain meshes might be incorrectly processed by `Shape Changer`'s delete mode
- [#1715] Fixed an issue where `Shape Changer` or `Mesh Cutter` could incorrectly delete all vertex color data in a mesh
- [#1719] `Scale Adjuster` did not update positions of child objects when editing directly using the inspector fields
- [#1726] Parameter drivers did not work properly when parameter types were adjusted after merging animators
- [#1728] Menu Items that did not have a reactive component attached to their game object, but did have a child object 
with a reactive component, would not function properly.
- [#1732] Static (always-on) reactive components would have had lower priority than the FX animator
- [#1750] Modular Avatar would generate too many Head Chop components in some cases, breaking the build

### Changed
- [#1705] Reactive Component initial states are now applied on non-VRChat platforms
- [#1729] `Shape Changer` components in `Set` mode will now override prior `Delete` mode settings. This reverses an
  accidental breaking change in 1.13.x.
- [#1732] In previous versions of Modular Avatar, static (always-on) reactive components would have had
  lower priority than the FX animator. This was a bug and has been fixed in this version; however, it's possible that this
  fix might cause some existing gimmicks to have different behavior.

## [1.13.4] - [2025-08-15]

### Fixed
- [#1682] Fixed a potential `NullReferenceException` when operating `ModularAvatarMenuItem`.
  (Fix provided by @Tliks)
- [#1683] Fixed an issue where renderers with a root bone under the head might end up with incorrect mesh bounds.
  (Fix provided by @ReinaS-64892)

## [1.13.3] - [2025-08-14]

### Fixed

- [#1679] Fix issues where meshes with a root bone under the head could be invisible in first person, when affected by
  a `MA Shape Changer` in delete mode.

## [1.13.2] - [2025-08-09]

### Fixed
- [#1671] Shape changer could cause VRChat crashes in certain worlds

## [1.13.1] - [2025-08-02]

### Fixed
- [#1653] Scene is always updated by `Blendshape Sync`
- [#1660] Deleted shapes were not applied when animations are blocked by VRChat safety settings.

## [1.13.0] - [2025-07-12]

**Note**: This release contains new, portable APIs in `ModularAvatarMenuItem` to allow (in the future) menu items to be
used in other platforms than VRChat. Plugins which generate menu items should be updated to use the new APIs; the old
APIs will be deprecated in a future release, and removed in a future 2.0 release.

### Added
- (Experimental feature) Enabled support for non-VRC platforms
- [#1594] Display the exceeded parameter count in the MA Information
- [#1604] Implement `MA Material Swap`
- [#1623] Implement `MA Platform Filter`
- [#1610] Added threshold setting to `Shape Changer`
- [#1629] Report a nonfatal error when an animator being merged has a broken layer (missing state machine)
- [#1635] Added `ModularAvatarMenuItem` APIs to allow menu items components to be created without a dependency on VRCSDK.
- [#1596] Added `MA Rename Collision Tags` component
  - This allows renaming of collision tags (Contacts) to unique names, similar to the auto-rename feature in MA Parameters

### Fixed
- [#1587] The Mesh Settings gizmo was not shown when in `SetOrInherit` mode
- [#1589] A `KeyNotFoundException` could occur when the target of a Merge Animator or Merge Motion component was null
- [#1605] Fixed an issue where the preview differed from the build result when multiple Material Setters conflicted
- [#1632] `Blendshape Sync` would not work in the editor when on a disabled object
- [#1633] `Blendshape Sync` would not be properly applied to the initial state of the avatar on build
- [#1634] Fixed compile errors when VRCSDK is not present in the project

### Changed
- [#1608] [#1610] Shape Changer will now delete shapekeys fully, even if animated
- [#1636] In `Match Write Defaults` mode, `Merge Animator` will no longer force layers to be write defaults ON when they
  contain only blend trees, if none of those blend trees are Direct Blend Trees.

## [1.12.5] - [2025-04-14]

### Fixed
- [#1555] Fixed compatibility regression from 1.11.x: VRC Animator Play Audio, when configured with an absolute path
  but merged with a relative-path merge animator component, will now detect that the indicated object does not
  exist, and treat the reference as an absolute path.
  - Note that if there is an object in the target path, then it will be treated as a relative path. Using
    addressing for Play Audio behaviors consistent with Merge Animator settings is therefore recommended as it will be
    more robust.
- [#1558] Fixed an issue where Merge Animators animating transforms in the base avatar's armature would break.
- Update NDMF dependency
  - Fixed an issue where duplicate layer entries in the VRChat Avatar Descriptor would cause all animator contents
    to be ignored.
  - Fixed a benign `NullReferenceException` at initialization
  - Fixed a NullReferenceException in AnimationIndex
  - Fixed an issue where animation curve paths being rewritten multiple times might be deleted

## [1.12.4] - [2025-04-10]

### Fixed
- [#1552] Merge Blend Tree failed to correct parameter types when the main avatar FX layer contained an int or bool
  parameter with the same name as one used in the blend tree.
- [#1553] Reactive components might generate states with incorrect write default settings

### Changed
- [#1551] Merge Animator will always set WD ON for single-state blendtree layers with no any state transitions.
  - This fixes compatibility issues with assets which relied on the prior behavior.

## [1.12.3] - [2025-04-05]

### Fixed
- Fixed issues with additive layers (via NDMF version upgrade)

### Changed
- [#1542] Merge Animator now will match WD settings for layers with a single state containing an animation clip,
  but not if it contains a blend tree. This fixes some compatibility issues introduced in 1.12 (where the behavior
  was changed to not match WD settings for single-state animation clips).
- [#1551] Merge Animator will always set WD ON for single-state blendtree layers with no any state transitions.

## [1.12.2] - [2025-04-03]

### Fixed
- [#1537] Curves which animated animator parameters, when added using a `Merge Motion` component, would not be updated by
  `Rename Parameters`

## [1.12.1] - [2025-04-02]

### Fixed
- [#1532] Modular Avatar has compiler errors in a newly created project

## [1.12.0] - [2025-04-01]

### Added
- Added CHANGELOG files
- [#1482] Added support for replacing pre-existing animator controllers to `Merge Animator`
- [#1481] Added [World Scale Object](https://m-a.nadena.dev/docs/reference/world-scale-object)
- [#1489] Added [`MA MMD Layer Control`](https://modular-avatar.nadena.dev/docs/general-behavior/mmd)

### Fixed
- [#1460] When importing parameter assets in MA Parameters, "local only" parameters were incorrectly treated as
  "animator only"
- [#1489] Fixed compatibility issues between `Merge Blend Tree` or reactive components and MMD worlds.
  - See [documentation](https://modular-avatar.nadena.dev/docs/general-behavior/mmd) for details on the new handling.
  - To disable this behavior, attach the new `MA VRChat Settings` component to any object on your avatar and disable the appropriate setting.
- [#1501] Unity keyboard shortcuts don't work when editing text fields on the MA Parameters component 
- [#1410] Motion overrides on synced layers are not updated for Bone Proxy/Merge Armature object movement
- [#1504] The internal `DelayDisable` layer no longer references unnecessary objects in some situations
  - This helps improve compatibility with AAO and other tools that track whether objects are animated 
- [#1508] Fix an issue where automatic compression of expressions menu icons would fail when the texture dimensions were
  not divisible by four.
- [#1513] Expression menu icon compression broke on iOS builds

### Changed
- [#1529] `MA Parameters` auto-rename and `MA Menu Item`'s automatic parameter feature now assign names based on the
  path of the object. This should improve compatibility with `MA Sync Parameter Sequence`
  - If you are using `MA Sync Parameter Sequence`, it's a good idea to empty your SyncedParams asset and reupload all
    platforms after updating to this version.
- [#1514] `Merge Blend Tree` is now `Merge Motion (Blend Tree)` and supports merging animation clips as well as blend trees
- [#1476] Switch ModularAvatarMergeAnimator and ModularAvatarMergeParameter to use new NDMF APIs (`IVirtualizeMotion` and `IVirtualizeAnimatorController`)
- [#1483] The Merge Animator "Match Avatar Write Defaults" option will no longer adjust write defaults on states in
  additive layers, or layers with only one state and no transitions.
- [#1429] Merge Armature will now allow you to merge humanoid bones with PhysBones attached in certain cases.
  - Specifically, child humanoid bones (if there are any) must be excluded from all attached Physbones. 
- [#1437] Create Toggle for Selection now creates submenus as necessary when multiple items are selected, and creates toggles as children.
- [#1499] When an audio source is controlled by an Object Toggle, disable the audio source when animations are blocked
  to avoid it unintentionally being constantly active.
- [#1502] `World Fixed Object` now uses `VRCParentConstraint` and is therefore compatible with Android builds 

## Older versions

Please see the github releases page at https://github.com/bdunderscore/modular-avatar/releases
