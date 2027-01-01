using System.Collections.Generic;
using AegisEditor.API.Enum;

namespace AegisEditor.API.Interfaces.Updates;

internal interface ITrackedObject
{
    void Capture();
    bool Poll(List<(PropertyUpdate propertyName, object value)> list);
}