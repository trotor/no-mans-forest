using System.Text.Json.Serialization;
using Nmf.Client.Campaign;
using Nmf.Client.Mission;
using Nmf.Client.Saves;
using Nmf.Sim.Orders;

namespace Nmf.Client;

/// <summary>
/// How the files are read and written, worked out when the game is built: ahead-of-time compilation (iOS) has no other way
/// (spec 2026-12-25-touch-ui-tips-design §8). Every kind of order is listed; a test finds one missing.
/// </summary>
[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata, IgnoreReadOnlyProperties = true)]
[JsonSerializable(typeof(SavedGame))]
[JsonSerializable(typeof(MoveOrder))]
[JsonSerializable(typeof(StopOrder))]
[JsonSerializable(typeof(SetStanceOrder))]
[JsonSerializable(typeof(FireAtOrder))]
[JsonSerializable(typeof(AreaFireOrder))]
[JsonSerializable(typeof(SetFirePolicyOrder))]
[JsonSerializable(typeof(AssaultOrder))]
[JsonSerializable(typeof(LootOrder))]
[JsonSerializable(typeof(CarryOrder))]
[JsonSerializable(typeof(FireMissionOrder))]
[JsonSerializable(typeof(AlertOrder))]
[JsonSerializable(typeof(CutLineOrder))]
[JsonSerializable(typeof(FirstAidOrder))]
[JsonSerializable(typeof(DropOrder))]
[JsonSerializable(typeof(PlannedAttackOrder))]
internal sealed partial class SaveJson : JsonSerializerContext;

[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata, WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(CampaignState))]
internal sealed partial class CampaignJson : JsonSerializerContext;

[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata, WriteIndented = true)]
[JsonSerializable(typeof(MissionProgress))]
[JsonSerializable(typeof(GameSettings))]
internal sealed partial class PlainJson : JsonSerializerContext;
