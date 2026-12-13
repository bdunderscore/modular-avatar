#nullable enable

using System;
using UnityEngine;

namespace nadena.dev.modular_avatar.test.SharedInterfaces
{
    public interface ITestSupport
    {
        private static ITestSupport? _instance;
    
        public static ITestSupport Instance
        {
            get => _instance ?? throw new Exception("Test support not initialized");
            set
            {
                if (_instance != null) throw new Exception("Test support already initialized");
                _instance = value;
            }
        }
    
        public void Setup()
        {
        }
    
        public void Teardown()
        {
        }
    
        bool ForceLegacyConstraintSmoothing { get; set; }
        public void ProcessAvatar(GameObject gameObject);
        public T? LoadAsset<T>(Type relativeType, string path) where T : UnityEngine.Object;
        public GameObject CreateTestAvatar(string name);
        void ActivateFX(GameObject avatar);
    }
}