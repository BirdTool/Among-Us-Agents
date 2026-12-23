using System;
using AMG.AI.Mind.StructuredAgentBrain.Decisions.Sabotages;
using AMG.AI.Services.MessagesService;
using AMG.Modules.AutoPlay;
using UnityEngine;

namespace AMG.UI;

public class ModUpdater(IntPtr ptr) : MonoBehaviour(ptr)
{
    private float _nextSabotageCheck;

    private void Update()
    {
        MessageServiceClass.Pump();
        PersistentAgent.Tick();
        AutoReturnToLobby.Tick();

        if (Time.time >= _nextSabotageCheck)
        {
            _nextSabotageCheck = Time.time + 0.25f;
            SabotageManager.CheckSabotageStateChange();
        }
    }
}
