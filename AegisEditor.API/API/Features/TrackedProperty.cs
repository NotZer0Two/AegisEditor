using System;
using System.Collections.Generic;
using AegisEditor.API.Enum;
using AegisEditor.API.Interfaces.Updates;

namespace AegisEditor.API.Features;

internal sealed class TrackedProperty<T>(
    PropertyUpdate property,
    Func<T> getter,
    Func<T, object> convert,
    Func<T, T, bool> equals,
    Action<T> onChanged) : ITrackedObject
{
    private T _last;

    public void Capture() => _last = getter();

    public bool Poll(List<(PropertyUpdate propertyName, object value)> list)
    {
        T current = getter();

        if (equals(_last, current))
            return false;

        _last = current;
        list.Add((property, convert != null ? convert(current) : current));
        onChanged?.Invoke(current);
        return true;
    }
}
