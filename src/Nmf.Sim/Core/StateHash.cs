using Nmf.Sim.Units;

namespace Nmf.Sim.Core;

/// <summary>Order-sensitive 64-bit fingerprint of the simulation state, used for determinism checks.</summary>
public static class StateHash
{
    /// <summary>Stable (not randomized per process) FNV-1a of a string; 0 for null.</summary>
    private static ulong Text(string? text)
    {
        if (text is null)
            return 0;
        ulong hash = 14695981039346656037UL;
        foreach (char c in text)
        {
            hash ^= c;
            hash *= 1099511628211UL;
        }
        return hash;
    }

    public static ulong Compute(Simulation sim)
    {
        var h = new Fnv1a64();
        h.Add((ulong)sim.Tick);
        var rng = sim.Rng.State;
        h.Add(rng.State);
        h.Add(rng.Increment);
        foreach (var unit in sim.Units)
        {
            h.Add(unit.Id.Value);
            h.Add((int)unit.Side);
            h.Add(unit.SpeedCmPerTick);
            h.Add(unit.Position.X);
            h.Add(unit.Position.Y);
            h.Add((int)unit.Stance);
            h.Add(unit.TargetStance is { } targetStance ? (int)targetStance + 1 : 0);
            h.Add(unit.StanceTicksLeft);
            h.Add((int)unit.MoveMode);
            h.Add(unit.IsMoving ? 1 : 0);
            if (unit.MoveTarget is { } target)
            {
                h.Add(1);
                h.Add(target.X);
                h.Add(target.Y);
            }
            else
            {
                h.Add(0);
            }
            h.Add(unit.PathIndex);
            h.Add(unit.Path.Count);
            foreach (var waypoint in unit.Path)
            {
                h.Add(waypoint.X);
                h.Add(waypoint.Y);
            }
            foreach (char c in unit.Weapon?.Id ?? "")
                h.Add(c);
            h.Add(unit.Ammo);
            h.Add(unit.Magazines);
            h.Add(Text(unit.Weapon?.Id));
            h.Add(Text(unit.GrenadeType?.Id));
            h.Add(unit.Looted ? 1 : 0);
            h.Add(unit.SearchedBySides);
            h.Add(unit.LootTarget is { } lootTarget ? lootTarget.Value + 1 : 0);
            h.Add(unit.Items.Count);
            foreach (var item in unit.Items)
                h.Add(Text(item.Id));
            h.Add(unit.IsLeader ? 1 : 0);
            h.Add(unit.Squad);
            h.Add(unit.AreaTarget is { } area ? area.X + 1 : 0);
            h.Add(unit.AreaTarget?.Y ?? 0);
            h.Add(unit.LeaderQualityPct);
            h.Add((int)unit.Wound);
            h.Add(unit.Hardy ? 1 : 0);
            h.Add(unit.OwnInitiative ? 1 : 0);
            h.Add(unit.ResumeTo is { } resume ? resume.X + 1 : 0);
            h.Add(unit.ResumeTo?.Y ?? 0);
            h.Add((ulong)unit.CoverFireUntil);
            h.Add((ulong)unit.WoundTick);
            h.Add(unit.Suppression);
            h.Add(unit.Morale);
            h.Add((int)unit.MoraleState);
            h.Add((int)unit.FirePolicy);
            h.Add((int)unit.Action);
            h.Add(unit.ActionTicksLeft);
            h.Add(unit.RoundsLeftInBurst);
            h.Add(unit.Target?.Value ?? 0);
            h.Add(unit.OrderedTarget?.Value ?? 0);
            h.Add((ulong)unit.LastShotTick);
            h.Add(unit.Retreated ? 1 : 0);
            h.Add(unit.MovedSinceVisionUpdate ? 1 : 0);
            h.Add(unit.Grenades);
            h.Add((ulong)unit.LastThrowTick);
            h.Add(unit.ThrowTarget?.Value ?? 0);
            h.Add(unit.Carrying?.Value ?? -1);
            h.Add(unit.CarriedBy?.Value ?? -1);
            h.Add(unit.HelpingCarry?.Value ?? -1);
            h.Add(unit.CarryTarget?.Value ?? -1);
            h.Add(unit.CarryHelped ? 1 : 0);
            h.Add(unit.ThrowPoint?.X ?? -1);
            h.Add(unit.ThrowPoint?.Y ?? -1);
            h.Add(unit.MeleeOpponent?.Value ?? 0);
            h.Add(unit.IsCaptured ? 1 : 0);
            h.Add(unit.AssaultTarget?.Value ?? 0);
            h.Add(unit.AutoPace ? 1 : 0);
            h.Add(unit.StanceOrdered ? 1 : 0);
            h.Add((ulong)unit.LastSuppressedTick);
            h.Add(unit.Nerve);
            h.Add(unit.BaseMorale);
            h.Add(unit.Marksmanship);
            h.Add(unit.Experience);
            h.Add((int)unit.Specialty);
            h.Add(unit.Bandaged ? 1 : 0);
            h.Add(unit.FirstAidTarget?.Value ?? -1);
            h.Add(unit.PaceWith?.Value ?? -1);
            h.Add(Text(unit.Name));
            h.Add(unit.TakingCover ? 1 : 0);
            h.Add(unit.CoverReactionPending ? 1 : 0);
            h.Add(unit.HoldsCoverStance ? 1 : 0);
            h.Add(unit.PlannedAttackId ?? -1);
            h.Add((int)unit.AttackRole);
            h.Add(unit.CoverThreat is { } threat ? threat.X + 1 : 0);
            h.Add(unit.CoverThreat?.Y ?? 0);
            h.Add(unit.MeleeSurprise ? 1 : 0);
            h.Add(unit.AssaultGoal.X);
            h.Add(unit.AssaultGoal.Y);
            h.Add(unit.OnSkis ? 1 : 0);
            h.Add(unit.HasAhkio ? 1 : 0);
            h.Add(unit.MoveRemainder);
            h.Add((int)unit.Alertness);
            h.Add((ulong)unit.AlertSinceTick);
            h.Add((ulong)unit.ReadyTick);
            h.Add((ulong)unit.ShoutTick);
            h.Add(unit.Shouted ? 1 : 0);
            h.Add((ulong)unit.FlareTick);
            h.Add(unit.AlarmAt.X);
            h.Add(unit.AlarmAt.Y);
        }
        h.Add(sim.Winter?.SnowCm ?? -1);
        h.Add((int)sim.Light);
        h.Add(sim.Fog ? 1 : 0);
        foreach (var cache in sim.Caches)
        {
            h.Add(Text(cache.Id));
            h.Add(cache.Served.Count);
            foreach (int man in cache.Served)
                h.Add(man);
        }
        foreach (var (at, until) in sim.FlareLights)
        {
            h.Add(at.X);
            h.Add(at.Y);
            h.Add((ulong)until);
        }
        foreach (var key in sim.Tracks.Keys.Order()) // in cell order, never the dictionary's
        {
            var track = sim.Tracks[key];
            h.Add(key);
            h.Add((ulong)track.BlueTick);
            h.Add((ulong)track.RedTick);
        }
        h.Add(sim.AlertnessOn(Side.Blue) ? 1 : 0);
        h.Add(sim.AlertnessOn(Side.Red) ? 1 : 0);
        foreach (var side in new[] { Side.Blue, Side.Red })
        {
            h.Add(sim.FlaresLeft(side));
            h.Add((ulong)sim.LastFlareTick(side));
        }
        foreach (var phone in sim.FieldPhones)
        {
            h.Add(Text(phone.Id));
            h.Add(phone.Called ? 1 : 0);
            h.Add(phone.Failed ? 1 : 0);
            h.Add(phone.CutAt?.X ?? -1);
            h.Add(phone.CutAt?.Y ?? -1);
            h.Add(phone.Caller?.Value ?? -1);
            h.Add((ulong)phone.CallDoneTick);
            h.Add(phone.Cutter?.Value ?? -1);
            h.Add(phone.CutPoint.X);
            h.Add(phone.CutPoint.Y);
            h.Add((ulong)phone.CutDoneTick);
        }
        foreach (var noise in sim.Noises)
        {
            h.Add(noise.At.X);
            h.Add(noise.At.Y);
            h.Add(noise.RadiusCm);
            h.Add((int)noise.Kind);
        }
        foreach (var side in new[] { Side.Blue, Side.Red })
        {
            foreach (var contact in sim.Knowledge(side).Contacts)
            {
                h.Add((int)side);
                h.Add(contact.Target.Value);
                h.Add((int)contact.Level);
                h.Add(contact.Position.X);
                h.Add(contact.Position.Y);
                h.Add(contact.Progress);
                h.Add((ulong)contact.LastUpdateTick);
                h.Add(contact.HeardShots ? 1 : 0);
                h.Add(Text(contact.SeenWeapon?.Id));
                h.Add(contact.SeenClass is { } seenClass ? (int)seenClass + 1 : 0);
                h.Add(contact.SeenLeader ? 1 : 0);
                h.Add((ulong)contact.LastFireTick);
            }
        }
        foreach (var attack in sim.PlannedAttacks)
        {
            h.Add(attack.Id);
            h.Add((int)attack.Phase);
            h.Add((ulong)attack.PhaseTick);
            h.Add((ulong)(attack.PinnedSince ?? -1));
            h.Add((ulong)(attack.FirstFireTick ?? -1));
            h.Add(attack.Fallen);
            h.Add(attack.AssaultLaunched ? 1 : 0);
            h.Add(attack.Replans);
            h.Add(attack.HoldBefore);
            h.Add(attack.Plan.Aim.X);
            h.Add(attack.Plan.Aim.Y);
            h.Add(attack.Centre.X);
            h.Add(attack.Centre.Y);
            foreach (var member in attack.Members)
                h.Add(member.Value);
            foreach (var enemy in attack.Position)
                h.Add(enemy.Value);
            foreach (var id in attack.Sent.Concat(attack.Settled).Select(id => id.Value).Order())
                h.Add(id);
            h.Add((ulong)attack.StartTick);
            h.Add((ulong)(attack.ChargeTick ?? -1));
            foreach (var (man, policy) in attack.PolicyBefore.OrderBy(p => p.Key.Value))
            {
                h.Add(man.Value);
                h.Add((int)policy);
            }
        }
        foreach (var mortar in sim.MortarSupports)
        {
            h.Add((int)mortar.Side);
            h.Add(mortar.Radio.Value);
            h.Add(mortar.Rounds);
            h.Add((int)mortar.Phase);
            h.Add(mortar.Target.X);
            h.Add(mortar.Target.Y);
            h.Add((ulong)mortar.NextTick);
            h.Add(mortar.Offset.X);
            h.Add(mortar.Offset.Y);
            h.Add(mortar.RangingFired);
            h.Add(mortar.EffectLeft);
            h.Add(mortar.RanOut ? 1 : 0);
            foreach (var (at, impact, ranging) in mortar.Shells)
            {
                h.Add(at.X);
                h.Add(at.Y);
                h.Add((ulong)impact);
                h.Add(ranging ? 1 : 0);
            }
        }
        foreach (var grenade in sim.Grenades)
        {
            h.Add(grenade.Id);
            h.Add(grenade.Thrower.Value);
            h.Add(grenade.From.X);
            h.Add(grenade.From.Y);
            h.Add(grenade.Landing.X);
            h.Add(grenade.Landing.Y);
            h.Add((ulong)grenade.ThrowTick);
            h.Add(grenade.Exploded ? 1 : 0);
        }
        return h.Value;
    }

    private sealed class Fnv1a64
    {
        private const ulong Prime = 1099511628211UL;
        public ulong Value { get; private set; } = 14695981039346656037UL;

        public void Add(int value) => Add((ulong)(uint)value);

        public void Add(ulong value)
        {
            for (int i = 0; i < 8; i++)
            {
                Value ^= (byte)(value >> (i * 8));
                Value = unchecked(Value * Prime);
            }
        }
    }
}
