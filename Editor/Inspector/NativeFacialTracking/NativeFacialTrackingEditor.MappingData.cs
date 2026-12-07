#nullable enable

#if MA_VRCSDK3_AVATARS_3_10_6_OR_NEWER
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;
using static nadena.dev.modular_avatar.core.ModularAvatarNativeFT;

namespace nadena.dev.modular_avatar.core.editor
{
    internal sealed partial class NativeFacialTrackingEditor
    {
        internal enum ShapeCategory
        {
            EyeGaze,
            Eyes,
            Brows,
            Nose,
            Cheeks,
            Jaw,
            Lips,
            Mouth,
            Tongue,
            Throat,
            Other,
            Visemes,
        }

        internal enum MappingEdit
        {
            Name,
            Multiplier,
            Remove,
            Key,
        }

        internal readonly struct MappingTreeNode
        {
            internal readonly ShapeCategory Category;
            internal readonly bool IsHeading;
            internal readonly string Key;
            internal readonly string Blendshape;
            internal readonly float Multiplier;
            internal readonly int Ordinal;
            internal readonly bool DuplicateLocked;

            internal MappingTreeNode(ShapeCategory category, bool isHeading, string key, string blendshape,
                float multiplier, int ordinal, bool duplicateLocked)
            {
                Category = category;
                IsHeading = isHeading;
                Key = key;
                Blendshape = blendshape;
                Multiplier = multiplier;
                Ordinal = ordinal;
                DuplicateLocked = duplicateLocked;
            }
        }

        private static readonly string[] MappingInputNames = NativeFacialTrackingConfigurationConverter.MappingInputNames;

        private const int MappingGroupCount = (int)ShapeCategory.Visemes + 1;

        private static readonly MappingCatalogEntry[] MappingCatalog = CreateMappingCatalog();
        private static readonly Dictionary<string, int> MappingInputIndices = MappingInputNames
            .Select((name, index) => new KeyValuePair<string, int>(name, index))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        internal static List<TreeViewItemData<MappingTreeNode>> BuildMappingRoots(BlendshapeSet? set, string? search,
            bool configuredOnly = false, Func<int, bool>? showEmptySlot = null)
        {
            IReadOnlyList<BlendshapeMapping?> mappings = set == null
                ? Array.Empty<BlendshapeMapping?>()
                : set.Mappings;
            var snapshot = new MappingSnapshot[MappingCatalog.Length];
            for (var ordinal = 0; ordinal < mappings.Count; ordinal++)
            {
                var mapping = mappings[ordinal];
                if (mapping == null || !MappingInputIndices.TryGetValue(mapping.InputName ?? "", out var index)) continue;

                ref var entry = ref snapshot[index];
                if (entry.Count++ == 0) entry.FirstOrdinal = ordinal;
                else (entry.AdditionalOrdinals ??= new List<int>()).Add(ordinal);
            }

            var groups = new List<TreeViewItemData<MappingTreeNode>>?[MappingGroupCount];
            for (var index = 0; index < MappingCatalog.Length; index++)
            {
                var catalog = MappingCatalog[index];
                var entry = snapshot[index];
                if (entry.Count == 0)
                {
                    AddIfVisible(index, new MappingTreeNode(catalog.Category, false, catalog.Key, "", 1, -1, false));
                    continue;
                }

                AddSlot(entry.FirstOrdinal, entry.Count > 1);
                if (entry.AdditionalOrdinals != null)
                    foreach (var ordinal in entry.AdditionalOrdinals)
                        AddSlot(ordinal, true);

                void AddSlot(int ordinal, bool duplicate)
                {
                    // The snapshot only records ordinals of present mappings.
                    var mapping = mappings[ordinal]!;
                    var id = duplicate ? MappingSlotId(ordinal) : index;
                    AddIfVisible(id, new MappingTreeNode(catalog.Category, false, catalog.Key,
                        mapping.BlendshapeName ?? "", mapping.Multiplier, ordinal, duplicate));
                }
            }

            for (var ordinal = 0; ordinal < mappings.Count; ordinal++)
            {
                var mapping = mappings[ordinal];
                var key = mapping?.InputName ?? "";
                if (key.Length == 0 && string.IsNullOrEmpty(mapping?.BlendshapeName)
                                    && showEmptySlot?.Invoke(ordinal) != true) continue;
                if (mapping != null && MappingInputIndices.ContainsKey(key)) continue;

                var leaf = new MappingTreeNode(ShapeCategory.Other, false, key, mapping?.BlendshapeName ?? "",
                    mapping?.Multiplier ?? 1, ordinal, false);
                AddIfVisible(MappingSlotId(ordinal), leaf);
            }

            var roots = new List<TreeViewItemData<MappingTreeNode>>(MappingGroupCount);
            for (var group = 0; group < groups.Length; group++)
            {
                if (groups[group] is not { } children) continue;
                var heading = new MappingTreeNode((ShapeCategory)group, true, "", "", 1, -1, false);
                roots.Add(new TreeViewItemData<MappingTreeNode>(MappingCatalog.Length + group, heading, children));
            }

            return roots;

            void AddIfVisible(int id, MappingTreeNode row)
            {
                if ((configuredOnly && string.IsNullOrEmpty(row.Blendshape)) || !Matches(row, search)) return;
                (groups[(int)row.Category] ??= new List<TreeViewItemData<MappingTreeNode>>())
                    .Add(new TreeViewItemData<MappingTreeNode>(id, row));
            }
        }

        private static int MappingSlotId(int ordinal) => MappingCatalog.Length + MappingGroupCount + ordinal;

        internal static bool EditMapping(SerializedProperty? mappings, MappingTreeNode row, MappingEdit edit,
            string? text = null, float multiplier = 1)
        {
            if (mappings == null || !mappings.isArray || row.IsHeading) return false;

            var known = MappingInputIndices.ContainsKey(row.Key);
            var ordinal = FindMappingOrdinal(mappings, row);
            var duplicate = known && FindUniqueMappingOrdinal(mappings, row.Key) == -2;
            if (row.DuplicateLocked != duplicate) return false;
            if (ordinal != row.Ordinal) return false;
            if (!known && ordinal < 0) return false;
            if (row.DuplicateLocked && edit != MappingEdit.Remove) return false;

            switch (edit)
            {
                case MappingEdit.Name:
                {
                    var value = text ?? "";
                    if (ordinal < 0)
                    {
                        if (string.IsNullOrEmpty(value)) return false;
                        AppendMappingSlot(mappings, row.Key).FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName)).stringValue = value;
                        return true;
                    }

                    var name = mappings.GetArrayElementAtIndex(ordinal).FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName));
                    if (name.stringValue == value) return false;
                    name.stringValue = value;
                    return true;
                }
                case MappingEdit.Multiplier:
                {
                    if (ordinal < 0 || float.IsNaN(multiplier)) return false;
                    var value = Mathf.Clamp(multiplier, 0, 10);
                    var property = mappings.GetArrayElementAtIndex(ordinal).FindPropertyRelative(nameof(BlendshapeMapping.m_multiplier));
                    if (property.floatValue == value) return false;
                    property.floatValue = value;
                    return true;
                }
                case MappingEdit.Remove:
                {
                    if (ordinal < 0) return false;
                    var slot = mappings.GetArrayElementAtIndex(ordinal);
                    var current = new MappingSlotValue(slot);
                    if (!current.Matches(row)) return false;
                    if (row.DuplicateLocked || !known)
                    {
                        if (current.Key.Length == 0 && current.Name.Length == 0) return false;
                        // Leave a tombstone so later prefab property paths do not shift.
                        slot.FindPropertyRelative(nameof(BlendshapeMapping.m_inputName)).stringValue = "";
                        slot.FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName)).stringValue = "";
                        return true;
                    }

                    if (current.Name.Length == 0) return false;
                    slot.FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName)).stringValue = "";
                    return true;
                }
                case MappingEdit.Key:
                {
                    if (known || ordinal < 0) return false;
                    var value = text ?? "";
                    var source = mappings.GetArrayElementAtIndex(ordinal);
                    var key = source.FindPropertyRelative(nameof(BlendshapeMapping.m_inputName));
                    if (key.stringValue == value) return false;
                    if (string.IsNullOrEmpty(value))
                    {
                        key.stringValue = "";
                        return true;
                    }
                    if (!MappingInputIndices.ContainsKey(value)) return false;
                    var targetOrdinal = FindUniqueMappingOrdinal(mappings, value, ordinal);
                    if (targetOrdinal == -2) return false;
                    var name = source.FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName)).stringValue;
                    var weight = source.FindPropertyRelative(nameof(BlendshapeMapping.m_multiplier)).floatValue;
                    var destination = targetOrdinal < 0
                        ? AppendMappingSlot(mappings, value)
                        : mappings.GetArrayElementAtIndex(targetOrdinal);
                    var destinationName = destination.FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName));
                    if (!string.IsNullOrEmpty(destinationName.stringValue)) return false;
                    destinationName.stringValue = name;
                    destination.FindPropertyRelative(nameof(BlendshapeMapping.m_multiplier)).floatValue = weight;
                    source = mappings.GetArrayElementAtIndex(ordinal);
                    source.FindPropertyRelative(nameof(BlendshapeMapping.m_inputName)).stringValue = "";
                    source.FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName)).stringValue = "";
                    return true;
                }
                default:
                    return false;
            }
        }

        private static int FindMappingOrdinal(SerializedProperty mappings, MappingTreeNode row)
        {
            if (row.Ordinal >= 0)
            {
                if (row.Ordinal >= mappings.arraySize) return -1;
                var key = mappings.GetArrayElementAtIndex(row.Ordinal).FindPropertyRelative(nameof(BlendshapeMapping.m_inputName)).stringValue;
                return key == row.Key ? row.Ordinal : -1;
            }

            return FindUniqueMappingOrdinal(mappings, row.Key);
        }

        private static int FindUniqueMappingOrdinal(SerializedProperty mappings, string inputName, int except = -1)
        {
            var found = -1;
            for (var ordinal = 0; ordinal < mappings.arraySize; ordinal++)
            {
                if (ordinal == except) continue;
                var key = mappings.GetArrayElementAtIndex(ordinal).FindPropertyRelative(nameof(BlendshapeMapping.m_inputName)).stringValue;
                if (key != inputName) continue;
                if (found >= 0) return -2;
                found = ordinal;
            }
            return found;
        }

        private static SerializedProperty AppendMappingSlot(SerializedProperty mappings, string inputName)
        {
            var ordinal = mappings.arraySize;
            mappings.InsertArrayElementAtIndex(ordinal);
            var slot = mappings.GetArrayElementAtIndex(ordinal);
            slot.FindPropertyRelative(nameof(BlendshapeMapping.m_inputName)).stringValue = inputName;
            slot.FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName)).stringValue = "";
            slot.FindPropertyRelative(nameof(BlendshapeMapping.m_multiplier)).floatValue = 1;
            return slot;
        }

        private static HashSet<string> OccupiedMappingKeys(SerializedProperty mappings, int except)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var occupied = new HashSet<string>(StringComparer.Ordinal);
            for (var ordinal = 0; ordinal < mappings.arraySize; ordinal++)
            {
                if (ordinal == except) continue;
                var slot = mappings.GetArrayElementAtIndex(ordinal);
                var key = slot.FindPropertyRelative(nameof(BlendshapeMapping.m_inputName)).stringValue;
                if (!seen.Add(key) || !string.IsNullOrEmpty(slot.FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName)).stringValue))
                    occupied.Add(key);
            }
            return occupied;
        }

        private static bool Matches(MappingTreeNode row, string? search)
        {
            return search is null or { Length: 0 }
                   || row.Key.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                   || row.Blendshape.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static MappingCatalogEntry[] CreateMappingCatalog()
        {
            var catalog = new MappingCatalogEntry[MappingInputNames.Length];
            var trackingCount = NativeFacialTrackingConfigurationConverter.TrackingKeyNames.Length;
            for (var index = 0; index < catalog.Length; index++)
            {
                var category = index < trackingCount
                    ? CategoryForTrackingKey((VRCAvatarDescriptor.FaceTrackingKey)index)
                    : ShapeCategory.Visemes;
                catalog[index] = new MappingCatalogEntry(MappingInputNames[index], category);
            }
            return catalog;
        }

        private static ShapeCategory CategoryForTrackingKey(VRCAvatarDescriptor.FaceTrackingKey key)
        {
            if (InRange(key, VRCAvatarDescriptor.FaceTrackingKey.EyeLookOutRight,
                    VRCAvatarDescriptor.FaceTrackingKey.EyeLookDownLeft)) return ShapeCategory.EyeGaze;
            if (InRange(key, VRCAvatarDescriptor.FaceTrackingKey.EyeClosedRight,
                    VRCAvatarDescriptor.FaceTrackingKey.EyeWideLeft)) return ShapeCategory.Eyes;
            if (InRange(key, VRCAvatarDescriptor.FaceTrackingKey.BrowPinchRight,
                    VRCAvatarDescriptor.FaceTrackingKey.BrowOuterUpLeft)) return ShapeCategory.Brows;
            if (InRange(key, VRCAvatarDescriptor.FaceTrackingKey.NasalDilationRight,
                    VRCAvatarDescriptor.FaceTrackingKey.NasalConstrictLeft)
                || InRange(key, VRCAvatarDescriptor.FaceTrackingKey.NoseSneerRight,
                    VRCAvatarDescriptor.FaceTrackingKey.NoseSneerLeft)) return ShapeCategory.Nose;
            if (InRange(key, VRCAvatarDescriptor.FaceTrackingKey.CheekSquintRight,
                    VRCAvatarDescriptor.FaceTrackingKey.CheekSuckLeft)) return ShapeCategory.Cheeks;
            if (InRange(key, VRCAvatarDescriptor.FaceTrackingKey.JawOpen,
                    VRCAvatarDescriptor.FaceTrackingKey.MouthClosed)) return ShapeCategory.Jaw;
            if (InRange(key, VRCAvatarDescriptor.FaceTrackingKey.LipSuckUpperRight,
                    VRCAvatarDescriptor.FaceTrackingKey.LipPuckerLowerLeft)) return ShapeCategory.Lips;
            if (InRange(key, VRCAvatarDescriptor.FaceTrackingKey.MouthUpperUpRight,
                    VRCAvatarDescriptor.FaceTrackingKey.MouthUpperDeepenLeft)
                || InRange(key, VRCAvatarDescriptor.FaceTrackingKey.MouthLowerDownRight,
                    VRCAvatarDescriptor.FaceTrackingKey.MouthTightenerLeft)) return ShapeCategory.Mouth;
            if (InRange(key, VRCAvatarDescriptor.FaceTrackingKey.TongueOut,
                    VRCAvatarDescriptor.FaceTrackingKey.TongueTwistLeft)) return ShapeCategory.Tongue;
            if (InRange(key, VRCAvatarDescriptor.FaceTrackingKey.SoftPalateClose,
                    VRCAvatarDescriptor.FaceTrackingKey.NeckFlexLeft)) return ShapeCategory.Throat;
            return ShapeCategory.Other;
        }

        private static bool InRange(VRCAvatarDescriptor.FaceTrackingKey key,
            VRCAvatarDescriptor.FaceTrackingKey first, VRCAvatarDescriptor.FaceTrackingKey last)
        {
            return key >= first && key <= last;
        }

        private readonly struct MappingCatalogEntry
        {
            internal readonly string Key;
            internal readonly ShapeCategory Category;

            internal MappingCatalogEntry(string key, ShapeCategory category)
            {
                Key = key;
                Category = category;
            }
        }

        private readonly struct MappingSlotValue
        {
            internal readonly string Key;
            internal readonly string Name;
            internal readonly float Multiplier;

            internal MappingSlotValue(SerializedProperty slot)
            {
                Key = slot.FindPropertyRelative(nameof(BlendshapeMapping.m_inputName)).stringValue;
                Name = slot.FindPropertyRelative(nameof(BlendshapeMapping.m_blendshapeName)).stringValue;
                Multiplier = slot.FindPropertyRelative(nameof(BlendshapeMapping.m_multiplier)).floatValue;
            }

            internal bool Matches(MappingTreeNode row) =>
                Key == row.Key && Name == row.Blendshape && Multiplier.Equals(row.Multiplier);
        }

        private struct MappingSnapshot
        {
            internal int Count;
            internal int FirstOrdinal;
            internal List<int>? AdditionalOrdinals;
        }
    }
}
#endif
