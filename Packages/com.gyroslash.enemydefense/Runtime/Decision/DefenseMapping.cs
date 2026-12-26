using System;
using System.Collections.Generic;
using EnemyDefense.Domain;

namespace EnemyDefense.Decision
{
    /// <summary>
    /// Geliş sektörünü savunma eylemine çeviren yapılandırılabilir tablo (ADR-0003).
    /// Değiştirilmesi FSM'i etkilemez.
    /// </summary>
    public sealed class DefenseMapping
    {
        private readonly DefenseAction[] _actions = new DefenseAction[8];

        public DefenseMapping(IReadOnlyDictionary<AttackDirectionSector, DefenseAction> actions)
        {
            if (actions == null)
                throw new ArgumentNullException(nameof(actions));

            for (var sector = AttackDirectionSector.East; sector <= AttackDirectionSector.SouthEast; sector++)
            {
                if (!actions.TryGetValue(sector, out var action))
                    throw new ArgumentException($"{sector} sektörü için eylem tanımlı değil.", nameof(actions));
                ContractGuard.Defined(action, nameof(actions));
                _actions[(int)sector] = action;
            }
        }

        /// <summary>
        /// ADR-0003 başlangıç tablosu: eylemler düşmanın gövdesine göredir; ekranın sağından
        /// gelen saldırı düşmanın soluna gelir.
        /// </summary>
        public static DefenseMapping MvpDefault { get; } = new DefenseMapping(
            new Dictionary<AttackDirectionSector, DefenseAction>
            {
                { AttackDirectionSector.East, DefenseAction.GuardLeft },
                { AttackDirectionSector.NorthEast, DefenseAction.GuardUp },
                { AttackDirectionSector.North, DefenseAction.GuardUp },
                { AttackDirectionSector.NorthWest, DefenseAction.GuardUp },
                { AttackDirectionSector.West, DefenseAction.GuardRight },
                { AttackDirectionSector.SouthWest, DefenseAction.Dodge },
                { AttackDirectionSector.South, DefenseAction.Dodge },
                { AttackDirectionSector.SouthEast, DefenseAction.Dodge }
            });

        /// <summary>Alt çaprazları da kalkanla karşılar; yalnızca tam alttan gelene kaçar.</summary>
        public static DefenseMapping NoLowDodge { get; } = new DefenseMapping(
            new Dictionary<AttackDirectionSector, DefenseAction>
            {
                { AttackDirectionSector.East, DefenseAction.GuardLeft },
                { AttackDirectionSector.NorthEast, DefenseAction.GuardUp },
                { AttackDirectionSector.North, DefenseAction.GuardUp },
                { AttackDirectionSector.NorthWest, DefenseAction.GuardUp },
                { AttackDirectionSector.West, DefenseAction.GuardRight },
                { AttackDirectionSector.SouthWest, DefenseAction.GuardRight },
                { AttackDirectionSector.South, DefenseAction.Dodge },
                { AttackDirectionSector.SouthEast, DefenseAction.GuardLeft }
            });

        /// <summary>Hiç kaçmaz: her yönü kalkanla karşılar.</summary>
        public static DefenseMapping GuardOnly { get; } = new DefenseMapping(
            new Dictionary<AttackDirectionSector, DefenseAction>
            {
                { AttackDirectionSector.East, DefenseAction.GuardLeft },
                { AttackDirectionSector.NorthEast, DefenseAction.GuardUp },
                { AttackDirectionSector.North, DefenseAction.GuardUp },
                { AttackDirectionSector.NorthWest, DefenseAction.GuardUp },
                { AttackDirectionSector.West, DefenseAction.GuardRight },
                { AttackDirectionSector.SouthWest, DefenseAction.GuardRight },
                { AttackDirectionSector.South, DefenseAction.GuardUp },
                { AttackDirectionSector.SouthEast, DefenseAction.GuardLeft }
            });

        public DefenseAction ActionFor(AttackDirectionSector sector)
        {
            ContractGuard.Defined(sector, nameof(sector));
            return _actions[(int)sector];
        }
    }
}
