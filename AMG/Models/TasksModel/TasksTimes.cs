using AMG.Enums;
using AMG.Interfaces;
using AMG.Utilities;
using UnityEngine;

namespace AMG.Models.TasksModel
{
    public class UploadDataTask : TaskTimer
    {
        public UploadDataTask()
        {
            RegularTimeToFinishTheStep = 10.0f;
            TimeDisturb = 0f;
            MaxSuspiciousDwellSeconds = 16.0f;
        }
    }

    public class AsteroidsTask : TaskTimer
    {
        public AsteroidsTask()
        {
            RegularTimeToFinishTheStep = 0.7f;
            TimeDisturb = 1.2f;
            MaxSuspiciousDwellSeconds = 27.0f;
        }
    }

    public class ResetReactorTask : TaskTimer
    {
        private const int TotalSteps = 5;
        public int CurrentStep = 0;
        private float[] _stepDurations;

        public ResetReactorTask()
        {
            RegularTimeToFinishTheStep = 15.0f;
            TimeDisturb = 0f;
            MaxSuspiciousDwellSeconds = 35.0f;
        }

        public override bool Execute()
        {
            if (Timer == float.MaxValue)
            {
                StartTimer();
                return false;
            }

            if (!IsReady) return false;

            CurrentStep++;
            return true;
        }

        public override void StartTimer()
        {
            if (_stepDurations == null || CurrentStep == 0)
                _stepDurations = GenerateIncreasingStepDurations();

            float duration = _stepDurations[Mathf.Clamp(CurrentStep, 0, TotalSteps - 1)];
            Timer = Time.time + duration;
        }

        private static float[] GenerateIncreasingStepDurations()
        {
            float[] weights = new float[TotalSteps];
            float sum = 0f;

            for (int i = 0; i < TotalSteps; i++)
            {
                weights[i] = i == 0
                    ? RandomizerExtensions.GetSecureRandomFloat(0.6f, 1.0f)
                    : weights[i - 1] + RandomizerExtensions.GetSecureRandomFloat(0.4f, 1.6f);
                sum += weights[i];
            }

            float targetTotal = RandomizerExtensions.GetSecureRandomFloat(14.0f, 19.2f);
            float scale = targetTotal / sum;
            for (int i = 0; i < TotalSteps; i++)
                weights[i] *= scale;

            return weights;
        }
    }

    public class EmptyGarbageTask : TaskTimer
    {
        public EmptyGarbageTask()
        {
            RegularTimeToFinishTheStep = 3.4f;
            TimeDisturb = 3.0f;
            MaxSuspiciousDwellSeconds = 6.0f;
        }
    }

    public class CleanO2Filter : TaskTimer
    {
        public CleanO2Filter()
        {
            RegularTimeToFinishTheStep = 0.5f;
            TimeDisturb = 1.5f;
            MaxSuspiciousDwellSeconds = 15.0f;
        }
    }

    public class FixWiringTask : TaskTimer
    {
        public FixWiringTask()
        {
            RegularTimeToFinishTheStep = 6f;
            TimeDisturb = 3.6f;
            MaxSuspiciousDwellSeconds = 18f;
        }
    }

    public class SubmitScanTask : TaskTimer
    {
        public SubmitScanTask()
        {
            RegularTimeToFinishTheStep = 10.0f;
            TimeDisturb = 0f;
        }
    }
}