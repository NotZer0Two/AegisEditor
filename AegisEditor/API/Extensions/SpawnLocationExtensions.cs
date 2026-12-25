using System.Linq;
using AegisEditor.API.Features.ScriptableObjects;
using LabApi.Features.Wrappers;
using MapGeneration;
using MapGeneration.Holidays;
using UnityEngine;

namespace AegisEditor.API.Extensions;

/// <summary>
/// Extensions for <see cref="SchematicSpawnpoint"/>.
/// </summary>
public static class SpawnLocationExtensions
{
    /// <summary>
    /// Tries and finds the position based on the spawn location.
    /// </summary>
    /// <param name="location">The location</param>
    /// <param name="pose">The pose</param>
    /// <returns>if it worked.</returns>
    public static bool TrySpawnPose(this SchematicSpawnpoint location, out Pose pose)
    {
        switch (location)
        {
            case FixedSpawnpointLocation fixedLocation:
                pose = new Pose(fixedLocation.Position, Quaternion.Euler(fixedLocation.Rotation));
                return true;
            case RoomSpawnpointLocation roomLocation:
                RoomIdentifier? room = roomLocation.Room.FindRoom();

                if (room == null)
                {
                    pose = Pose.identity;
                    return false;
                }

                bool isChristmas = HolidayUtils.IsHolidayActive(HolidayType.Christmas);
                bool isHalloween = HolidayUtils.IsHolidayActive(HolidayType.Halloween);

                if (isChristmas && !roomLocation.Christmas)
                {
                    pose = Pose.identity;
                    return false;
                }

                if (isHalloween && !roomLocation.Halloween)
                {
                    pose = Pose.identity;
                    return false;   
                }

                return room.TryGetPose(
                    roomLocation.LocalPosition,
                    Quaternion.Euler(roomLocation.LocalRotation),
                    out pose);
            default:
                pose = Pose.identity;
                return false;
        }
    }
}