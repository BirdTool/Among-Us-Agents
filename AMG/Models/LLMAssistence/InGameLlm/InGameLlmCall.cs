using System;
using System.Threading;
using System.Threading.Tasks;
using AMG.AI.LLM;
using AMG.AI.Services.ChatService;
using AMG.Enums;
using AMG.Enums.LLMEnums;
using AMG.Interfaces;
using AMG.Models.LLM;
using AMG.Utilities;

namespace AMG.Models.LLMAssistence.InGameLlm
{
    // One in-game question to the LLM. Independent from the meeting chat (no Profiles, no agent classes):
    // it goes straight to the router and is polled on the Unity main thread.
    public sealed class InGameLlmCall<T> where T : class
    {
        private readonly Task<ILLMResponse<string, T>> _task;
        private readonly CancellationTokenSource _cts;

        public string Label { get; }
        public bool IsDone => _task.IsCompleted;

        private InGameLlmCall(string label, Task<ILLMResponse<string, T>> task, CancellationTokenSource cts)
        {
            Label = label;
            _task = task;
            _cts = cts;
        }

        // null = no request sent (dry run): the caller uses its fallback.
        public static InGameLlmCall<T> Start(string label, string systemPrompt, string userPrompt, float timeoutSeconds,
                                             int maxTokens = 400, LlmEffortEnum? effort = LlmEffortEnum.Low)
        {
            if (ChatMode.LlmDryRun)
            {
                LogManager.LogInfo($"[LLM In-Game {label}] DRY RUN (no request sent).\n[system] {systemPrompt}\n[user] {userPrompt}");
                return null;
            }

            var request = new LlmRequest<T>
            {
                SystemPrompt = systemPrompt,
                Messages = [new LlmMessage(LlmRole.User, userPrompt)],
                MaxTokens = maxTokens,
                JsonMode = true,
                Effort = effort,
                Consumer = LlmConsumer.InGame
            };

            var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
            var ct = cts.Token;
            var task = Task.Run(() => LlmApiRouter.RequestAsync(request, ct), ct);
            return new InGameLlmCall<T>(label, task, cts);
        }

        // false = still waiting. true = finished: value is the answer, or null with error filled.
        public bool TryHarvest(out T value, out string error)
        {
            value = null;
            error = null;
            if (!_task.IsCompleted) return false;

            if (_task.IsCanceled) error = "Cancelled";
            else if (_task.IsFaulted) error = _task.Exception?.GetBaseException().Message ?? "Exception";
            else if (_task.Result == null) error = "No response";
            else if (_task.Result.HasError) error = _task.Result.Error;
            else value = _task.Result.Response;

            if (error != null) LogManager.LogWarning($"[LLM In-Game {Label}] failed: {error}");
            _cts.Dispose();
            return true;
        }

        public void Cancel()
        {
            try { if (!_task.IsCompleted) _cts.Cancel(); }
            catch (ObjectDisposedException) { }
        }
    }
}
