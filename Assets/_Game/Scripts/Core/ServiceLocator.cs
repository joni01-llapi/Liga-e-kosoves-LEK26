using System;
using System.Collections.Generic;
using UnityEngine;

namespace LEK26.Core
{
    /// <summary>
    /// Service Locator pattern for decoupled dependency injection.
    /// All game systems register themselves here for global access.
    /// Promotes loose coupling and testability.
    /// </summary>
    public static class ServiceLocator
    {
        private static readonly Dictionary<Type, object> _services = new Dictionary<Type, object>();
        private static readonly Dictionary<Type, List<object>> _multiServices = new Dictionary<Type, List<object>>();

        /// <summary>
        /// Registers a service instance by its interface type.
        /// </summary>
        public static void Register<T>(T service) where T : class
        {
            Type type = typeof(T);
            if (_services.ContainsKey(type))
            {
                Debug.LogWarning($"[ServiceLocator] Overwriting existing service of type {type.Name}");
            }
            _services[type] = service;
        }

        /// <summary>
        /// Registers a service with multiple implementations (e.g., multiple input handlers).
        /// </summary>
        public static void RegisterMulti<T>(T service) where T : class
        {
            Type type = typeof(T);
            if (!_multiServices.ContainsKey(type))
            {
                _multiServices[type] = new List<object>();
            }
            _multiServices[type].Add(service);
        }

        /// <summary>
        /// Gets a registered service by interface type.
        /// </summary>
        public static T Get<T>() where T : class
        {
            Type type = typeof(T);
            if (_services.TryGetValue(type, out object service))
            {
                return service as T;
            }
            Debug.LogError($"[ServiceLocator] Service of type {type.Name} not registered!");
            return null;
        }

        /// <summary>
        /// Gets all registered implementations of a type.
        /// </summary>
        public static List<T> GetAll<T>() where T : class
        {
            Type type = typeof(T);
            if (_multiServices.TryGetValue(type, out List<object> services))
            {
                List<T> result = new List<T>();
                foreach (var s in services) result.Add(s as T);
                return result;
            }
            return new List<T>();
        }

        /// <summary>
        /// Checks if a service is registered.
        /// </summary>
        public static bool IsRegistered<T>() where T : class
        {
            return _services.ContainsKey(typeof(T));
        }

        /// <summary>
        /// Clears all registered services. Use only on scene transitions.
        /// </summary>
        public static void Clear()
        {
            _services.Clear();
            _multiServices.Clear();
        }
    }
}
