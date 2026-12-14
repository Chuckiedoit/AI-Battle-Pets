using System.Diagnostics;

namespace BattlePets
{
    // A weekly meter may represent a different service from the chat adapter.
    // Never pass configured endpoints, prompts or credentials to the shell.
    internal static class PetActivation
    {
        internal static string Target(PetConfig pet)
        {
            if (pet.Mode != HpMode.Weekly) return null;
            switch (pet.WeeklyKind)
            {
                case WeeklySource.Muse: return "https://muse.ai/";
                case WeeklySource.Codex: return @"shell:AppsFolder\OpenAI.Codex_2p2nqsd0c76g0!App";
                case WeeklySource.Claude: return "https://claude.ai/";
                case WeeklySource.OpenRouter: return "https://openrouter.ai/chat";
                default: return null;
            }
        }

        internal static string Hint(PetConfig pet)
        {
            return Target(pet) == null ? L.T("单击提问", "Click to ask")
                : L.T("打开 ", "Open ") + pet.WeeklyKind;
        }
    }
}
