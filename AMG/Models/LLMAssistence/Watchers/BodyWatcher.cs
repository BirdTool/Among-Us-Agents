using System;
using AMG.Utilities;
using UnityEngine;

namespace AMG.Models.LLMAssistence
{
    public partial class LLMDefaultAssistence
    {
        protected const float DISTURB_TIME_TO_REPORT = 1.5f;
        protected const float TIME_TO_REPORT = 0.7f;
        protected float _willReportIn = 0;

        protected virtual Func<bool> BodyWatcher()
        {
            if (Brain.NearbyBodiesInVision.Count == 0) return null;

            float reportAt = Time.time + Utils.GetDisturbTime(TIME_TO_REPORT, DISTURB_TIME_TO_REPORT);

            return () =>
            {
                if (Utils.IsMeeting) return true;
                if (Brain.NearbyBodiesInVision.Count == 0) return true;
                if (Time.time < reportAt) return false;

                // TODO

                return true;
            };
        }
    }
}