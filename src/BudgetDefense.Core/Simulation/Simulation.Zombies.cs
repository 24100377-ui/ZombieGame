using BudgetDefense.Core.Models;

namespace BudgetDefense.Core.Simulation;

public sealed partial class Simulation
{
    private ZombieInstance CreateZombie(ZombieDefinition def, int row, double x, bool isFromGiant)
    {
        var zombie = new ZombieInstance
        {
            Id = _nextZombieId++,
            Definition = def,
            Row = row,
            X = x,
            PrevX = x,
            Hp = def.MaxHp,
            MaxHp = def.MaxHp,
            IsFromGiant = isFromGiant,
            State = ZombieState.Moving,
            JumpsLeft = def.Jump?.MaxJumps ?? 0,
            ShovelUsesLeft = def.Shovel?.MaxUses ?? 0,
            ThrowsLeft = def.Giant?.ThrowTriggerXs.Count ?? 0,
        };

        if (def.Shovel is not null)
        {
            zombie.State = ZombieState.Emerging;
            zombie.StateDuration = def.Shovel.EmergeTime;
            zombie.StateTimer = def.Shovel.EmergeTime;
        }

        return zombie;
    }

    private void UpdateZombies(double dt)
    {
        int countAtStart = _zombies.Count;
        for (int i = 0; i < countAtStart; i++)
        {
            var zombie = _zombies[i];
            if (!zombie.IsAlive) continue;

            zombie.PrevX = zombie.X;

            if (zombie.ShovelCooldown > 0)
            {
                zombie.ShovelCooldown = Math.Max(0, zombie.ShovelCooldown - dt);
            }

            if (zombie.ThrowCooldown > 0)
            {
                zombie.ThrowCooldown = Math.Max(0, zombie.ThrowCooldown - dt);
            }

            switch (zombie.State)
            {
                case ZombieState.Moving:
                    UpdateMoving(zombie, dt);
                    break;
                case ZombieState.AttackingPlant:
                    UpdateAttacking(zombie, dt);
                    break;
                case ZombieState.Jumping:
                    UpdateJumping(zombie, dt);
                    break;
                case ZombieState.Digging:
                    UpdateDigging(zombie, dt);
                    break;
                case ZombieState.Emerging:
                    UpdateEmerging(zombie, dt);
                    break;
                case ZombieState.Throwing:
                    UpdateThrowing(zombie, dt);
                    break;
                case ZombieState.Stunned:
                    UpdateStunned(zombie, dt);
                    break;
                case ZombieState.Recovering:
                    UpdateRecovering(zombie, dt);
                    break;
                case ZombieState.Dead:
                default:
                    break;
            }

            if (Outcome == BattleOutcome.Defeat)
            {
                break;
            }
        }
    }

    // ---------------------------------------------------------------------
    // Moving / target queries
    // ---------------------------------------------------------------------

    private void UpdateMoving(ZombieInstance zombie, double dt)
    {
        // Jumper: proactively leaps over the FIRST plant of any kind on its path.
        var jump = zombie.Definition.Jump;
        if (jump is not null && zombie.JumpsLeft > 0)
        {
            var jumpPlant = FindJumpTarget(zombie, jump.TriggerRange);
            if (jumpPlant is not null)
            {
                StartJump(zombie, jumpPlant, jump);
                return;
            }
        }

        // Giant: stops at each configured X to throw one imp.
        var giant = zombie.Definition.Giant;
        if (giant is not null && zombie.ThrowsLeft > 0 && zombie.ThrowCooldown <= 0)
        {
            int triggerIndex = zombie.ThrowsDone;
            if (triggerIndex < giant.ThrowTriggerXs.Count && zombie.X <= giant.ThrowTriggerXs[triggerIndex])
            {
                StartThrow(zombie, giant);
                return;
            }
        }

        var blocker = FindContactBlockingPlant(zombie);
        if (blocker is not null)
        {
            EngageBlocker(zombie, blocker);
            return;
        }

        zombie.X -= zombie.Definition.MoveSpeed * dt;
        if (zombie.X <= SimConstants.HomeX)
        {
            Breach(zombie);
        }
    }

    private PlantInstance? FindJumpTarget(ZombieInstance zombie, double triggerRange)
    {
        PlantInstance? best = null;
        foreach (var plant in _plants)
        {
            if (!plant.IsAlive || plant.Row != zombie.Row) continue;
            double distance = zombie.X - plant.Col;
            if (distance < -0.05 || distance > triggerRange) continue;
            if (best is null || plant.Col > best.Col) best = plant;
        }

        return best;
    }

    private PlantInstance? FindContactBlockingPlant(ZombieInstance zombie)
    {
        PlantInstance? blocker = null;
        foreach (var plant in _plants)
        {
            if (!plant.IsAlive || plant.Row != zombie.Row || !plant.BlocksZombies) continue;
            if (!IsBlockingContact(zombie, plant)) continue;
            if (blocker is null || plant.Col > blocker.Col) blocker = plant;
        }

        return blocker;
    }

    private static bool IsBlockingContact(ZombieInstance zombie, PlantInstance plant)
    {
        if (!plant.IsAlive || plant.Row != zombie.Row || !plant.BlocksZombies) return false;
        double gap = zombie.X - plant.Col;
        return gap >= -0.05 && gap <= SimConstants.ContactRange + 0.02;
    }

    private void EnterMoving(ZombieInstance zombie)
    {
        zombie.State = ZombieState.Moving;
        zombie.StateTimer = 0;
        zombie.StateDuration = 0;
        zombie.TargetPlantId = null;
        zombie.AttackTimer = 0;

        Emit(
            SimEventType.ZombieMoveStarted,
            $"{zombie.Name} tiếp tục di chuyển.",
            zombieId: zombie.Id,
            zombieKind: zombie.Kind,
            row: zombie.Row,
            x: zombie.X);
    }

    // ---------------------------------------------------------------------
    // Attacking plants (shared by all zombie kinds)
    // ---------------------------------------------------------------------

    private void EngageBlocker(ZombieInstance zombie, PlantInstance blocker)
    {
        var shovel = zombie.Definition.Shovel;
        if (shovel is not null && zombie.ShovelUsesLeft > 0 && zombie.ShovelCooldown <= 0 && blocker.Col >= 1)
        {
            StartDigging(zombie, blocker, shovel);
            return;
        }

        EnterAttacking(zombie, blocker);
    }

    private void EnterAttacking(ZombieInstance zombie, PlantInstance blocker)
    {
        zombie.State = ZombieState.AttackingPlant;
        zombie.StateTimer = 0;
        zombie.StateDuration = 0;
        zombie.TargetPlantId = blocker.Id;
        zombie.AttackTimer = 0;

        Emit(
            SimEventType.ZombieStateChanged,
            $"{zombie.Name} tấn công {blocker.Name}!",
            plantId: blocker.Id,
            zombieId: zombie.Id,
            zombieKind: zombie.Kind,
            row: zombie.Row,
            col: blocker.Col,
            x: zombie.X);
    }

    private void UpdateAttacking(ZombieInstance zombie, double dt)
    {
        var target = FindPlantById(zombie.TargetPlantId);
        if (target is null || !IsBlockingContact(zombie, target))
        {
            var nextTarget = FindContactBlockingPlant(zombie);
            if (nextTarget is null)
            {
                EnterMoving(zombie);
            }
            else
            {
                EnterAttacking(zombie, nextTarget);
            }

            return;
        }

        zombie.AttackTimer += dt;
        double interval = zombie.Definition.AttackInterval;
        if (zombie.AttackTimer + 1e-9 < interval) return;

        zombie.AttackTimer -= interval;
        if (zombie.AttackTimer < 0) zombie.AttackTimer = 0;

        double damage = zombie.Definition.AttackDamage;
        Emit(
            SimEventType.ZombieAttackedPlant,
            $"{zombie.Name} tấn công {target.Name} (-{damage:0} HP).",
            plantId: target.Id,
            zombieId: zombie.Id,
            zombieKind: zombie.Kind,
            row: zombie.Row,
            col: target.Col,
            x: zombie.X,
            value: damage,
            source: DamageSource.ZombieAttack);
        ApplyPlantDamage(target, damage, DamageSource.ZombieAttack, zombie);
    }

    // ---------------------------------------------------------------------
    // Jumper
    // ---------------------------------------------------------------------

    private void StartJump(ZombieInstance zombie, PlantInstance target, JumpSettings jump)
    {
        zombie.JumpsLeft--;
        zombie.JumpsUsed++;
        zombie.State = ZombieState.Jumping;
        zombie.StateDuration = jump.Duration;
        zombie.StateTimer = jump.Duration;
        zombie.TargetPlantId = target.Id;
        zombie.AttackTimer = 0;
        zombie.JumpStartX = zombie.X;
        zombie.JumpLandX = target.Col - jump.LandingBack;

        Emit(
            SimEventType.ZombieJumpStarted,
            $"{zombie.Name} lấy đà nhảy qua {target.Name}!",
            plantId: target.Id,
            zombieId: zombie.Id,
            zombieKind: zombie.Kind,
            row: zombie.Row,
            col: target.Col,
            x: zombie.X,
            value: jump.Duration);
    }

    private void UpdateJumping(ZombieInstance zombie, double dt)
    {
        zombie.StateTimer -= dt;
        double progress = zombie.StateDuration <= 0
            ? 1.0
            : Math.Clamp(1.0 - zombie.StateTimer / zombie.StateDuration, 0.0, 1.0);
        zombie.X = zombie.JumpStartX + (zombie.JumpLandX - zombie.JumpStartX) * progress;

        if (zombie.StateTimer > 1e-9) return;

        zombie.StateTimer = 0;
        zombie.X = zombie.JumpLandX;
        zombie.TargetPlantId = null;

        Emit(
            SimEventType.ZombieJumpLanded,
            $"{zombie.Name} tiếp đất ở cột {Math.Floor(zombie.X + 0.5) + 1:0}.",
            zombieId: zombie.Id,
            zombieKind: zombie.Kind,
            row: zombie.Row,
            x: zombie.X);

        if (zombie.X <= SimConstants.HomeX)
        {
            Breach(zombie);
            return;
        }

        EnterMoving(zombie);
    }

    // ---------------------------------------------------------------------
    // Shoveler: emerging, digging windup, fling/collision, recovery
    // ---------------------------------------------------------------------

    private void UpdateEmerging(ZombieInstance zombie, double dt)
    {
        var shovel = zombie.Definition.Shovel!;
        zombie.StateTimer -= dt;
        if (zombie.StateTimer > 1e-9) return;

        zombie.StateTimer = 0;
        Emit(
            SimEventType.ZombieEmerged,
            $"{zombie.Name} đã trồi lên khỏi mặt đất.",
            zombieId: zombie.Id,
            zombieKind: zombie.Kind,
            row: zombie.Row,
            x: zombie.X,
            value: shovel.EmergeTime);
        EnterMoving(zombie);
    }

    private void StartDigging(ZombieInstance zombie, PlantInstance target, ShovelSettings shovel)
    {
        zombie.State = ZombieState.Digging;
        zombie.StateDuration = shovel.Windup;
        zombie.StateTimer = shovel.Windup;
        zombie.TargetPlantId = target.Id;
        zombie.AttackTimer = 0;

        Emit(
            SimEventType.ZombieDigStarted,
            $"{zombie.Name} vung xẻng nhắm vào {target.Name}!",
            plantId: target.Id,
            zombieId: zombie.Id,
            zombieKind: zombie.Kind,
            row: zombie.Row,
            col: target.Col,
            x: zombie.X,
            value: shovel.Windup);
    }

    private void UpdateDigging(ZombieInstance zombie, double dt)
    {
        var shovel = zombie.Definition.Shovel!;
        var target = FindPlantById(zombie.TargetPlantId);

        if (target is null || !IsBlockingContact(zombie, target) || target.Col < 1)
        {
            // Target was removed or pushed away by another effect: cancel without spending a shovel use.
            zombie.ShovelCooldown = Math.Max(zombie.ShovelCooldown, 1.0);
            zombie.TargetPlantId = null;
            EnterMoving(zombie);
            return;
        }

        zombie.StateTimer -= dt;
        if (zombie.StateTimer > 1e-9) return;

        zombie.StateTimer = 0;
        ResolveFling(zombie, target, shovel);
    }

    private void ResolveFling(ZombieInstance zombie, PlantInstance target, ShovelSettings shovel)
    {
        int fromCol = target.Col;
        int toCol = fromCol - 1;
        var occupant = GetPlantAt(zombie.Row, toCol);

        if (occupant is not null)
        {
            // Collision rule: atomic destination check. Neither plant moves, neither is overwritten;
            // both lose CollisionDamage HP.
            Emit(
                SimEventType.PlantCollision,
                $"{zombie.Name} hất {target.Name} vào {occupant.Name}: va chạm, cả hai nhận {shovel.CollisionDamage:0} sát thương!",
                plantId: target.Id,
                otherPlantId: occupant.Id,
                zombieId: zombie.Id,
                zombieKind: zombie.Kind,
                row: zombie.Row,
                col: fromCol,
                toCol: toCol,
                x: zombie.X,
                value: shovel.CollisionDamage,
                source: DamageSource.PlantCollision);
            ApplyPlantDamage(target, shovel.CollisionDamage, DamageSource.PlantCollision, zombie);
            ApplyPlantDamage(occupant, shovel.CollisionDamage, DamageSource.PlantCollision, zombie);
        }
        else
        {
            // Move atomically: free the old slot, then occupy the destination slot.
            ClearGridSlot(target);
            target.Col = toCol;
            _grid[zombie.Row, toCol] = target;

            Emit(
                SimEventType.PlantFlung,
                $"{zombie.Name} hất {target.Name} từ cột {fromCol + 1} sang cột {toCol + 1}.",
                plantId: target.Id,
                plantKind: target.Kind,
                zombieId: zombie.Id,
                zombieKind: zombie.Kind,
                row: zombie.Row,
                col: fromCol,
                toCol: toCol,
                x: zombie.X,
                value: shovel.FlingDamage,
                source: DamageSource.FlingImpact);

            ApplyPlantDamage(target, shovel.FlingDamage, DamageSource.FlingImpact, zombie);
        }

        zombie.ShovelUsesLeft--;
        zombie.ShovelUsesDone++;
        zombie.ShovelCooldown = shovel.Cooldown;
        zombie.TargetPlantId = null;
        zombie.AttackTimer = 0;
        zombie.State = ZombieState.Recovering;
        zombie.StateDuration = shovel.Recover;
        zombie.StateTimer = shovel.Recover;

        Emit(
            SimEventType.ZombieStateChanged,
            $"{zombie.Name} lùi lại sau cú hất.",
            zombieId: zombie.Id,
            zombieKind: zombie.Kind,
            row: zombie.Row,
            x: zombie.X);
    }

    private void UpdateRecovering(ZombieInstance zombie, double dt)
    {
        zombie.StateTimer -= dt;
        if (zombie.StateTimer > 1e-9) return;

        zombie.StateTimer = 0;
        EnterMoving(zombie);
    }

    // ---------------------------------------------------------------------
    // Giant: Throwing imps
    // ---------------------------------------------------------------------

    private void StartThrow(ZombieInstance zombie, GiantSettings giant)
    {
        zombie.State = ZombieState.Throwing;
        zombie.StateDuration = giant.Windup;
        zombie.StateTimer = giant.Windup;
        zombie.TargetPlantId = null;
        zombie.AttackTimer = 0;

        Emit(
            SimEventType.ZombieStateChanged,
            $"{zombie.Name} nhấc Imp lên chuẩn bị ném!",
            zombieId: zombie.Id,
            zombieKind: zombie.Kind,
            row: zombie.Row,
            x: zombie.X);
    }

    private void UpdateThrowing(ZombieInstance zombie, double dt)
    {
        zombie.StateTimer -= dt;
        if (zombie.StateTimer > 1e-9) return;

        zombie.StateTimer = 0;
        ResolveThrow(zombie, zombie.Definition.Giant!);
        EnterMoving(zombie);
    }

    private void ResolveThrow(ZombieInstance zombie, GiantSettings giant)
    {
        int landingCol = 0;
        PlantInstance? occupant = null;
        double landingX = Math.Max(giant.MinLandingX, zombie.X - giant.ThrowDistance);

        landingCol = Math.Clamp((int)Math.Floor(landingX + 0.5), 0, Level.Columns - 1);
        occupant = GetPlantAt(zombie.Row, landingCol);

        if (occupant is not null)
        {
            // Occupied landing cell: the imp appears just to the right of the plant, never on its cell.
            landingX = landingCol + SimConstants.ContactRange + 0.05;
            landingX = Math.Min(landingX, zombie.X - 0.25);
        }
        else
        {
            landingX = Math.Clamp(landingX, giant.MinLandingX, Math.Max(giant.MinLandingX, zombie.X - 0.05));
        }

        var imp = CreateZombie(_db.GetZombie(ZombieKind.Imp), zombie.Row, landingX, isFromGiant: true);
        _pendingImps.Add(imp);

        zombie.ThrowsDone++;
        zombie.ThrowsLeft = Math.Max(0, zombie.ThrowsLeft - 1);
        zombie.ThrowCooldown = giant.ThrowCooldown;

        Emit(
            SimEventType.ZombieImpThrown,
            occupant is not null
                ? $"{zombie.Name} ném Imp! Ô đáp bị chiếm bởi {occupant.Name}, nên Imp xuất hiện ngay bên phải cây đó."
                : $"{zombie.Name} ném Imp về phía cột {landingCol + 1}!",
            zombieId: zombie.Id,
            otherZombieId: imp.Id,
            zombieKind: zombie.Kind,
            row: zombie.Row,
            col: landingCol,
            x: landingX,
            value: imp.MaxHp,
            flag: occupant is not null,
            source: null);
        _ = imp;
    }

    // ---------------------------------------------------------------------
    // Stunned (reserved for future abilities; fully handled by the state machine)
    // ---------------------------------------------------------------------

    private void UpdateStunned(ZombieInstance zombie, double dt)
    {
        zombie.StateTimer -= dt;
        if (zombie.StateTimer > 1e-9) return;

        zombie.StateTimer = 0;
        EnterMoving(zombie);
    }
}
