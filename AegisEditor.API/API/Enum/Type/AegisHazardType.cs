using AegisEditor.API.Attributes;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

namespace AegisEditor.API.Enum;

/// <summary>
/// Hazard type.
/// </summary>
public enum AegisHazardType
{
    [AssetsName("Sinkhole")]
    Sinkhole,
    
    [AssetsName("Amnestic Cloud Hazard")]
    Amnestic,
    
    [AssetsName("TantrumObj")]
    Tantrum,
    
    [AssetsName("TantrumObj (Brown Candy)")]
    BrownCandy,
}