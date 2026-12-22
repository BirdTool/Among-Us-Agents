using AMG.Enums;
using AMG.Interfaces;
using UnityEngine;

namespace AMG.Models.Signals
{
    public class VentSignal(PlayerControl player, bool isLeaving, PlayerControl apparentPlayer,
        Vector2 position, bool isInvisible) : ISignalClass
    {
        public SignalsEnum Signal => IsLeaving ? SignalsEnum.VENT_LEAVE : SignalsEnum.VENT_ENTER;

        public PlayerControl Player { get; } = player;

        public PlayerControl ApparentPlayer { get; } = apparentPlayer;

        public Vector2 Position { get; } = position;

        public bool IsLeaving { get; } = isLeaving;

        public bool IsInvisible { get; } = isInvisible;
    }
}
