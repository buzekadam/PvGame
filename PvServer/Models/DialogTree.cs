using System.Collections.Generic;

namespace PvServer.Models
{
    // =========================================================================
    // DialogTree.cs - A branching conversation system for NPCs.
    // Think of it like a "choose your own adventure" book:
    //   - Each "node" is something the NPC says.
    //   - Each node has "options" the player can choose.
    //   - Each option leads to the next node (or ends the conversation).
    // =========================================================================

    /// <summary>
    /// A complete dialog tree for one NPC, loaded from dialogs.json.
    /// </summary>
    public class DialogTree
    {
        // The ID of the first node where the conversation starts
        public string StartNode { get; set; } = "start";

        // All the dialog nodes, keyed by their ID
        public Dictionary<string, DialogNode> Nodes { get; set; } = new Dictionary<string, DialogNode>();
    }

    /// <summary>
    /// A single point in the conversation - what the NPC says and what the player can reply.
    /// </summary>
    public class DialogNode
    {
        // The text the NPC says at this point in the conversation
        public string Text { get; set; } = "";

        // The choices available to the player
        public List<DialogOption> Options { get; set; } = new List<DialogOption>();
    }

    /// <summary>
    /// One reply option the player can choose during a dialog.
    /// </summary>
    public class DialogOption
    {
        // The text shown to the player (e.g., "Tell me more about the demon.")
        public string Text { get; set; } = "";

        // The ID of the next dialog node this option leads to.
        // If null, the conversation ends when this option is chosen.
        public string? NextNode { get; set; }
    }
}
