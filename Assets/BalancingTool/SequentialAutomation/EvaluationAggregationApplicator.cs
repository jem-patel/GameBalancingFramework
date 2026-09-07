using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

public static class EvaluationAggregationApplicator
{
    private static readonly string[] MemberNames =
    {
        "EvaluationAggregationMethod",
        "EvaluationAggregationMode",
        "EvaluationAggregateMethod",
        "EvaluationMethod",
        "AggregationMethod",
        "FitnessAggregationMethod"
    };

    public static bool TrySet(object configuration, string requestedValue, out object previousValue)
    {
        previousValue = null;
        if (configuration == null || string.IsNullOrWhiteSpace(requestedValue))
            return false;

        Type type = configuration.GetType();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        foreach (string name in MemberNames)
        {
            PropertyInfo property = type.GetProperty(name, flags);
            if (property != null && property.CanRead && property.CanWrite)
            {
                previousValue = property.GetValue(configuration);
                if (TryConvert(requestedValue, property.PropertyType, out object converted))
                {
                    property.SetValue(configuration, converted);
                    return true;
                }
            }

            FieldInfo field = type.GetField(name, flags);
            if (field != null)
            {
                previousValue = field.GetValue(configuration);
                if (TryConvert(requestedValue, field.FieldType, out object converted))
                {
                    field.SetValue(configuration, converted);
                    return true;
                }
            }
        }

        Debug.LogError(
            "[Experiment] Could not find a writable evaluation aggregation member on " +
            $"{type.Name}. Checked: {string.Join(", ", MemberNames)}.");
        return false;
    }

    public static bool TryRestore(object configuration, object previousValue)
    {
        if (configuration == null)
            return false;

        Type type = configuration.GetType();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        foreach (string name in MemberNames)
        {
            PropertyInfo property = type.GetProperty(name, flags);
            if (property != null && property.CanWrite &&
                IsCompatible(property.PropertyType, previousValue))
            {
                property.SetValue(configuration, previousValue);
                return true;
            }

            FieldInfo field = type.GetField(name, flags);
            if (field != null && IsCompatible(field.FieldType, previousValue))
            {
                field.SetValue(configuration, previousValue);
                return true;
            }
        }

        return false;
    }

    private static bool TryConvert(string requestedValue, Type targetType, out object converted)
    {
        converted = null;

        if (targetType == typeof(string))
        {
            converted = requestedValue;
            return true;
        }

        Type nullableType = Nullable.GetUnderlyingType(targetType);
        Type effectiveType = nullableType ?? targetType;

        if (effectiveType.IsEnum)
        {
            string normalizedRequested = Normalize(requestedValue);
            string match = Enum.GetNames(effectiveType)
                .FirstOrDefault(name => Normalize(name) == normalizedRequested);

            if (match == null)
                return false;

            converted = Enum.Parse(effectiveType, match);
            return true;
        }

        return false;
    }

    private static bool IsCompatible(Type targetType, object value)
    {
        if (value == null)
            return !targetType.IsValueType || Nullable.GetUnderlyingType(targetType) != null;

        return targetType.IsInstanceOfType(value);
    }

    private static string Normalize(string value)
    {
        return new string((value ?? string.Empty)
            .Where(char.IsLetterOrDigit)
            .Select(char.ToLowerInvariant)
            .ToArray());
    }
}
