// ReSharper disable InconsistentNaming

using AegisEditor.API.Attributes;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
namespace AegisEditor.API.Enum;

[AssetsEnum]
public enum SpawnableDoorType
{
    [AssetsName("LCZ BreakableDoor")]
    LightContainment,
    
    [AssetsName("HCZ BreakableDoor")]
    HeavyContainment,
    
    [AssetsName("EZ BreakableDoor")]
    Entrance,
    
    [AssetsName("HCZ BulkDoor")]
    BulkDoor,
    
    [AssetsName("914 Door")]
    Door914,
    
    [AssetsName("GarageDoor_White Variant")]
    GarageDoorWhite,
    
    [AssetsName("GarageDoor_White_Tall")]
    GarageDoorWhiteTall,
    
    [AssetsName("GarageDoor_Yellow")]
    GarageDoorYellow,
    
    [AssetsName("Keycard Pryable GateDoor")]
    GateDoor,
    
    [AssetsName("SZ Exterior Double Door")]
    SZ_Exterior_Double,
    
    [AssetsName("SZ Exterior Single door")]
    SZ_Exterior_Single,
    
    [AssetsName("SZ Interior Single door")]
    SZ_Interior_Single,
}