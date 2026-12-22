using AMG.AI.Services.ChatService.Llm.Agents;
using AMG.Enums.LLMEnums;
using AMG.Utilities;

namespace AMG.AI.Services.ChatService.Llm.LlmCommands
{
    [LlmCommand.Create(
        Name = "startGame",
        Type = LlmCommandTypeEnum.Private_Action,
        Explanation = "Start the match countdown immediately. Use ONLY when you are the host and multiple players ask to start.",
        AllowedModels = [typeof(LobbyAgent)])]
    public class StartGame : CommandClass
    {
        public override bool IsAvailable(LlmCommandContext ctx)
        {
            return Utils.IsLobby
                && Utils.IsRealHost()
                && GameStartManager.Instance != null
                && GameStartManager.Instance.startState == GameStartManager.StartingStates.NotStarting
                && PlayerControl.AllPlayerControls.Count >= GameStartManager.Instance.MinPlayers;
        }

        public override (bool success, string message) Execute(LlmCommandContext ctx, string[] args)
        {
            if (!Utils.IsLobby)
                return (false, "Not in lobby.");

            if (!Utils.IsRealHost() || GameStartManager.Instance == null)
                return (false, "You are not the lobby host.");

            if (GameStartManager.Instance.startState != GameStartManager.StartingStates.NotStarting)
                return (false, "The match countdown has already started.");

            if (PlayerControl.AllPlayerControls.Count < GameStartManager.Instance.MinPlayers)
                return (false, "Not enough players in the lobby to start.");

            GameStartManager.Instance.BeginGame();
            return (true, "Match countdown started.");
        }
    }
}