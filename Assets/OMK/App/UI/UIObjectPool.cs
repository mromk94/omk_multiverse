using System;
using System.Collections.Generic;
using UnityEngine;

namespace OMK.App
{
    /// <summary>
    /// Minimal pooling for uGUI elements: rows, radar blips, markers.
    /// Get() reuses a deactivated element or grows via the factory;
    /// Release() deactivates and returns it to the free stack. No
    /// GameObject churn at runtime — the itel A300+ never sees marker GC.
    /// </summary>
    public sealed class UIObjectPool
    {
        readonly Transform _parent;
        readonly Func<RectTransform> _factory;
        readonly Stack<RectTransform> _free = new Stack<RectTransform>();
        readonly HashSet<RectTransform> _active = new HashSet<RectTransform>();

        /// <param name="prewarm">Elements created (deactivated) up front.</param>
        public UIObjectPool(Transform parent, int prewarm, Func<RectTransform> factory)
        {
            _parent = parent ?? throw new ArgumentNullException(nameof(parent));
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            for (int i = 0; i < prewarm; i++)
            {
                RectTransform item = _factory();
                item.gameObject.SetActive(false);
                _free.Push(item);
            }
        }

        public int ActiveCount => _active.Count;

        /// <summary>Activates a pooled element under the pool parent.</summary>
        public RectTransform Get()
        {
            RectTransform item = _free.Count > 0 ? _free.Pop() : _factory();
            item.SetParent(_parent, false);
            item.gameObject.SetActive(true);
            _active.Add(item);
            return item;
        }

        public void Release(RectTransform item)
        {
            if (item == null || !_active.Remove(item))
                return;
            item.gameObject.SetActive(false);
            _free.Push(item);
        }

        /// <summary>Deactivates every active element.</summary>
        public void ReleaseAll()
        {
            foreach (RectTransform item in _active)
            {
                item.gameObject.SetActive(false);
                _free.Push(item);
            }
            _active.Clear();
        }
    }
}
