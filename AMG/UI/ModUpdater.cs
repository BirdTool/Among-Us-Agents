using System;
using AMG.Sabotage;
using AMG.AI.Services.MessagesService;
using AMG.Modules.AutoPlay;
using UnityEngine;
using AMG.Utilities;

namespace AMG.UI;

public class ModUpdater(IntPtr ptr) : MonoBehaviour(ptr)
{
    private const float SABOTAGE_UPDATE_RATE = 0.25f;
    private const float BODIES_UPDATE_RATE = 1f;

    private float _nextSabotageCheck;
    private float _nextBodiesCheck;

    private void Update()
    {
        MessageServiceClass.Pump();
        PersistentAgent.Tick();
        AutoReturnToLobby.Tick();

        if (Time.time >= _nextSabotageCheck)
        {
            _nextSabotageCheck = Time.time + SABOTAGE_UPDATE_RATE;
            SabotageManager.CheckSabotageStateChange();
        }

        if (Utils.IsShip && Time.time >= _nextBodiesCheck)
        {
            _nextBodiesCheck = Time.time + BODIES_UPDATE_RATE;
            Utils.Round.RemoveNonDeadBodies();
        }
    }
}
