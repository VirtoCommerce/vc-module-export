using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using VirtoCommerce.ExportModule.Core.Model;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.ExportModule.Data.Extensions
{
    public static class ExportDataQueryExtensions
    {
        /// <summary>
        /// How many levels of nested entities a property path is followed. Deeper entities are not exported.
        /// </summary>
        public const int MaxPropertyPathDepth = 10;

        public static void FilterProperties(this ExportDataQuery dataQuery, object obj, string baseMemberName = null)
        {
            FilterProperties(dataQuery, obj, baseMemberName, depth: 0, new HashSet<object>(ReferenceEqualityComparer.Instance));
        }

        // path: the objects from the root to obj; a reference back to one of them is a cycle and is not followed
        private static void FilterProperties(ExportDataQuery dataQuery, object obj, string baseMemberName, int depth, HashSet<object> path)
        {
            var includedProperties = dataQuery.IncludedProperties;
            if (includedProperties.IsNullOrEmpty())
            {
                return;
            }

            path.Add(obj);
            try
            {
                foreach (var property in obj.GetType().GetProperties().Where(x => x.CanRead && x.CanWrite))
                {
                    FilterProperty(dataQuery, obj, property, property.GetDerivedName(baseMemberName), depth, path);
                }
            }
            finally
            {
                path.Remove(obj);
            }
        }

        private static void FilterProperty(ExportDataQuery dataQuery, object obj, System.Reflection.PropertyInfo property, string propertyName, int depth, HashSet<object> path)
        {
            var includedProperties = dataQuery.IncludedProperties;

            // Entity or a collection of entities
            if (property.PropertyType.IsEntityReference())
            {
                if (depth >= MaxPropertyPathDepth ||
                    !includedProperties.Any(x => x.FullName.StartsWith($"{propertyName}.", StringComparison.InvariantCultureIgnoreCase)))
                {
                    property.SetValue(obj, null);
                }
                else
                {
                    FilterNested(dataQuery, obj, property, propertyName, depth, path);
                }
            }
            else if (!includedProperties.Any(x => x.FullName.Equals(propertyName, StringComparison.InvariantCultureIgnoreCase)))
            {
                property.SetValue(obj, null);
            }
        }

        private static void FilterNested(ExportDataQuery dataQuery, object obj, System.Reflection.PropertyInfo property, string propertyName, int depth, HashSet<object> path)
        {
            var value = property.GetValue(obj, null);
            if (value == null)
            {
                return;
            }

            if (path.Contains(value))
            {
                // A reference back to an object being exported: a cycle
                property.SetValue(obj, null);
                return;
            }

            if (value is IEnumerable values && typeof(IEnumerable).IsAssignableFrom(property.PropertyType))
            {
                foreach (var item in values.Cast<object>().Where(x => x != null && !path.Contains(x)))
                {
                    FilterProperties(dataQuery, item, propertyName, depth + 1, path);
                }
            }
            else
            {
                FilterProperties(dataQuery, value, propertyName, depth + 1, path);
            }
        }
    }
}
