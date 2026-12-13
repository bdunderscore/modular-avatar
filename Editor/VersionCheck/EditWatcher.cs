#nullable enable

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace nadena.dev.modular_avatar.editor.version
{
    internal sealed class EditWatcher : IDisposable
    {
        internal static EditWatcher Instance { get; } = new();

        public event Action<Object>? Changed;
        public event Action<GameObject>? Created;

        public EditWatcher()
        {
            ObjectChangeEvents.changesPublished += OnChangesPublished;
        }

        public void Dispose()
        {
            ObjectChangeEvents.changesPublished -= OnChangesPublished;
        }

        private void OnChangesPublished(ref ObjectChangeEventStream stream)
        {
            var changed = new HashSet<Object>();
            var created = new HashSet<Object>();

            for (var i = 0; i < stream.length; i++)
            {
                switch (stream.GetEventType(i))
                {
                    case ObjectChangeKind.ChangeGameObjectOrComponentProperties:
                    {
                        stream.GetChangeGameObjectOrComponentPropertiesEvent(
                            i, out var changeEvent);

#if UNITY_6000_5_OR_NEWER
                        var changedObject = EditorUtility.EntityIdToObject(changeEvent.entityId);
#else
                        var changedObject = EditorUtility.InstanceIDToObject(changeEvent.instanceId);
#endif
                        if (changedObject != null) changed.Add(changedObject);
                        break;
                    }
                    case ObjectChangeKind.CreateGameObjectHierarchy:
                    {
                        stream.GetCreateGameObjectHierarchyEvent(i, out var createEvent);

#if UNITY_6000_5_OR_NEWER
                        var createdObject = EditorUtility.EntityIdToObject(createEvent.entityId);
#else
                        var createdObject = EditorUtility.InstanceIDToObject(createEvent.instanceId);
#endif
                        if (createdObject != null) created.Add(createdObject);
                        break;
                    }
                }
            }

            foreach (var target in created)
            {
                if (target is GameObject go) Created?.Invoke(go);
            }

            foreach (var target in changed)
            {
                Changed?.Invoke(target);
            }
        }
    }
}