using BudgetDefense.Core.Models;

namespace BudgetDefense.Core.Simulation;

public sealed partial class Simulation
{
    private void UpdatePlants(double dt)
    {
        for (int i = 0; i < _plants.Count; i++)
        {
            var plant = _plants[i];
            if (!plant.IsAlive) continue;

            switch (plant.Kind)
            {
                case PlantKind.Peashooter:
                    UpdatePeashooter(plant, dt);
                    break;
                case PlantKind.PotatoMine:
                    UpdatePotatoMine(plant, dt);
                    break;
                case PlantKind.Blover:
                    UpdateConsumable(plant, dt, HasBloverTarget, ResolveBlover);
                    break;
                case PlantKind.Jalapeno:
                    UpdateConsumable(plant, dt, HasJalapenoTarget, ResolveJalapeno);
                    break;
                case PlantKind.CherryBomb:
                    UpdateConsumable(plant, dt, HasCherryTarget, ResolveCherryBomb);
                    break;
                case PlantKind.WallNut:
                default:
                    break;
            }
        }
    }

    // ---------------------------------------------------------------------
    // Peashooter
    // ---------------------------------------------------------------------

    private void UpdatePeashooter(PlantInstance plant, double dt)
    {
        if (plant.Cooldown > 0)
        {
            plant.Cooldown = Math.Max(0, plant.Cooldown - dt);
        }

        if (plant.Cooldown > 0 || !HasPeashooterTarget(plant)) return;

        FirePea(plant);
        plant.Cooldown = plant.Definition.AttackInterval;
    }

    private bool HasPeashooterTarget(PlantInstance plant)
    {
        var def = plant.Definition;
        foreach (var zombie in _zombies)
        {
            if (zombie.Row != plant.Row) continue;
            if (!zombie.CanBeDamagedBy(DamageSource.Pea)) continue;
            if (zombie.X >= plant.Col - 0.15 && zombie.X <= plant.Col + def.AttackRange) return true;
        }

        return false;
    }

    private void FirePea(PlantInstance plant)
    {
        var def = plant.Definition;
        double startX = plant.Col + 0.38;
        var pea = new ProjectileInstance
        {
            Id = _nextProjectileId++,
            OwnerPlantId = plant.Id,
            Row = plant.Row,
            X = startX,
            PrevX = startX,
            Speed = def.ProjectileSpeed,
            Damage = def.AttackDamage,
            MaxX = plant.Col + def.AttackRange + 0.5,
            Active = true,
        };
        _projectiles.Add(pea);

        Emit(
            SimEventType.PlantFired,
            $"{plant.Name} bắn đạn.",
            plantId: plant.Id,
            plantKind: plant.Kind,
            row: plant.Row,
            col: plant.Col,
            x: startX,
            value: def.AttackDamage);
    }

    private void UpdateProjectiles(double dt)
    {
        if (_projectiles.Count == 0) return;

        for (int i = 0; i < _projectiles.Count; i++)
        {
            var pea = _projectiles[i];
            if (!pea.Active) continue;

            pea.PrevX = pea.X;
            pea.X += pea.Speed * dt;

            ZombieInstance? hit = null;
            foreach (var zombie in _zombies)
            {
                if (zombie.Row != pea.Row || !zombie.CanBeDamagedBy(DamageSource.Pea)) continue;

                bool intersects = zombie.X + SimConstants.PeaHitRadius >= pea.PrevX
                    && zombie.X - SimConstants.PeaHitRadius <= pea.X;
                if (!intersects) continue;

                if (hit is null || zombie.X < hit.X || (Math.Abs(zombie.X - hit.X) < 1e-12 && zombie.Id < hit.Id))
                {
                    hit = zombie;
                }
            }

            if (hit is not null)
            {
                pea.Active = false;
                ApplyDamage(hit, pea.Damage, DamageSource.Pea, pea.OwnerPlantId);
            }
            else if (pea.X > pea.MaxX)
            {
                pea.Active = false;
            }
        }
    }

    // ---------------------------------------------------------------------
    // Consumables
    // ---------------------------------------------------------------------

    /// <summary>
    /// Shared consumable pipeline: per-kind trigger filter -> optional activation delay -> per-kind resolve.
    /// The trigger condition is NEVER shared: every kind passes its own predicate.
    /// </summary>
    private void UpdateConsumable(
        PlantInstance plant,
        double dt,
        Func<PlantInstance, bool> hasTarget,
        Action<PlantInstance> resolve)
    {
        if (!plant.IsAlive) return;

        if (!plant.IsTriggered)
        {
            if (!hasTarget(plant)) return;

            var def = plant.Definition;
            plant.IsTriggered = true;
            plant.TriggerDuration = Math.Max(0, def.ActivationDelay);
            plant.TriggerTimer = plant.TriggerDuration;

            Emit(
                SimEventType.PlantTriggered,
                $"{plant.Name} đã kích hoạt!",
                plantId: plant.Id,
                plantKind: plant.Kind,
                row: plant.Row,
                col: plant.Col,
                value: plant.TriggerDuration);

            if (plant.TriggerTimer <= 0)
            {
                resolve(plant);
            }

            return;
        }

        plant.TriggerTimer -= dt;
        if (plant.TriggerTimer <= 0)
        {
            resolve(plant);
        }
    }

    private void UpdatePotatoMine(PlantInstance plant, double dt)
    {
        var def = plant.Definition;
        if (!plant.Armed)
        {
            plant.ArmTimer = Math.Min(def.ArmTime, plant.ArmTimer + dt);
            if (plant.ArmTimer + 1e-9 >= def.ArmTime)
            {
                plant.Armed = true;
                plant.ArmTimer = def.ArmTime;
                Emit(
                    SimEventType.PlantArmed,
                    $"{plant.Name} đã kích hoạt xong và sẵn sàng nổ.",
                    plantId: plant.Id,
                    plantKind: plant.Kind,
                    row: plant.Row,
                    col: plant.Col);
            }
        }

        if (!plant.Armed) return;

        UpdateConsumable(plant, dt, HasMineTarget, ResolvePotatoMine);
    }

    private bool HasMineTarget(PlantInstance plant)
    {
        var def = plant.Definition;
        foreach (var zombie in _zombies)
        {
            if (!zombie.CanBeDamagedBy(DamageSource.PotatoMine)) continue;
            if (zombie.Row != plant.Row) continue;
            if (Math.Abs(zombie.X - plant.Col) <= def.TriggerRange) return true;
        }

        return false;
    }

    private void ResolvePotatoMine(PlantInstance plant)
    {
        var def = plant.Definition;
        Emit(
            SimEventType.PlantExploded,
            $"{plant.Name} phát nổ!",
            plantId: plant.Id,
            plantKind: plant.Kind,
            row: plant.Row,
            col: plant.Col,
            value: def.Damage);

        for (int i = 0; i < _zombies.Count; i++)
        {
            var zombie = _zombies[i];
            if (zombie.Row != plant.Row) continue;
            if (Math.Abs(zombie.X - plant.Col) > def.EffectRadius) continue;
            ApplyDamage(zombie, def.Damage, DamageSource.PotatoMine, plant.Id);
        }

        ConsumePlant(plant, "Khoai Tây Nổ đã biến mất sau khi nổ.");
    }

    // ---- Blover ----

    private bool HasBloverTarget(PlantInstance plant)
    {
        var def = plant.Definition;
        foreach (var zombie in _zombies)
        {
            if (!zombie.IsAlive || zombie.Row != plant.Row || !zombie.Definition.WindVulnerable) continue;
            if (zombie.X >= plant.Col - def.EffectBackward && zombie.X <= plant.Col + def.TriggerRange) return true;
        }

        return false;
    }

    private void ResolveBlover(PlantInstance plant)
    {
        var def = plant.Definition;

        // Snapshot targets first so the resolution order is fixed (ascending zombie ID).
        var targets = new List<ZombieInstance>();
        foreach (var zombie in _zombies)
        {
            if (!zombie.IsAlive || zombie.Row != plant.Row || !zombie.Definition.WindVulnerable) continue;
            if (zombie.X >= plant.Col - def.EffectBackward && zombie.X <= plant.Col + def.EffectForward)
            {
                targets.Add(zombie);
            }
        }

        Emit(
            SimEventType.PlantWind,
            $"{plant.Name} tạo luồng gió mạnh!",
            plantId: plant.Id,
            plantKind: plant.Kind,
            row: plant.Row,
            col: plant.Col,
            value: def.Knockback);

        foreach (var zombie in targets)
        {
            if (!zombie.IsAlive) continue;

            if (zombie.Definition.WindKilled)
            {
                // Wind is the one damage source that reaches an airborne Jumper.
                ApplyDamage(zombie, 99999, DamageSource.BloverWind, plant.Id);
                continue;
            }

            double oldX = zombie.X;
            double newX = Math.Min(Level.Columns - 0.25, oldX + def.Knockback);
            zombie.X = newX;

            if (zombie.State == ZombieState.AttackingPlant)
            {
                zombie.State = ZombieState.Moving;
                zombie.StateTimer = 0;
                zombie.StateDuration = 0;
                zombie.AttackTimer = 0;
                zombie.TargetPlantId = null;
            }

            Emit(
                SimEventType.ZombieKnockedBack,
                $"{zombie.Name} bị gió đẩy lùi {newX - oldX:0.00} cột.",
                zombieId: zombie.Id,
                zombieKind: zombie.Kind,
                plantId: plant.Id,
                row: zombie.Row,
                x: newX,
                value: newX - oldX);
        }

        ConsumePlant(plant, "Quạt đã hoạt động và biến mất.");
    }

    // ---- Jalapeno ----

    private bool HasJalapenoTarget(PlantInstance plant)
    {
        var def = plant.Definition;
        foreach (var zombie in _zombies)
        {
            if (zombie.Row != plant.Row || !zombie.CanBeDamagedBy(DamageSource.Jalapeno)) continue;
            if (zombie.X >= plant.Col - def.EffectBackward && zombie.X <= plant.Col + def.TriggerRange) return true;
        }

        return false;
    }

    private void ResolveJalapeno(PlantInstance plant)
    {
        var def = plant.Definition;
        Emit(
            SimEventType.PlantExploded,
            $"{plant.Name} thiêu rụi toàn bộ hàng {plant.Row + 1}!",
            plantId: plant.Id,
            plantKind: plant.Kind,
            row: plant.Row,
            col: plant.Col,
            value: def.Damage);

        for (int i = 0; i < _zombies.Count; i++)
        {
            var zombie = _zombies[i];
            if (zombie.Row != plant.Row) continue;
            ApplyDamage(zombie, def.Damage, DamageSource.Jalapeno, plant.Id);
        }

        ConsumePlant(plant, "Ớt Lửa đã cháy hết và biến mất.");
    }

    // ---- Cherry Bomb ----

    private bool HasCherryTarget(PlantInstance plant)
    {
        var def = plant.Definition;
        foreach (var zombie in _zombies)
        {
            if (!zombie.CanBeDamagedBy(DamageSource.CherryBomb)) continue;
            if (Math.Abs(zombie.Row - plant.Row) > 1) continue;
            if (zombie.X >= plant.Col - def.EffectBackward && zombie.X <= plant.Col + def.TriggerRange) return true;
        }

        return false;
    }

    private void ResolveCherryBomb(PlantInstance plant)
    {
        var def = plant.Definition;
        Emit(
            SimEventType.PlantExploded,
            $"{plant.Name} nổ tung quanh ô ({plant.Row + 1},{plant.Col + 1})!",
            plantId: plant.Id,
            plantKind: plant.Kind,
            row: plant.Row,
            col: plant.Col,
            value: def.Damage);

        for (int i = 0; i < _zombies.Count; i++)
        {
            var zombie = _zombies[i];
            if (Math.Abs(zombie.Row - plant.Row) > 1) continue;
            if (Math.Abs(zombie.X - plant.Col) > def.EffectRadius) continue;
            ApplyDamage(zombie, def.Damage, DamageSource.CherryBomb, plant.Id);
        }

        ConsumePlant(plant, "Cherry Bomb đã nổ và biến mất.");
    }
}
