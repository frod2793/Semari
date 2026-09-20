using System;
using System.Collections.Generic;

namespace GW_Devpirot.Automation.Multiplayer
{
    public enum MultiplayerInteractionActor
    {
        Host,
        Client
    }

    public enum MultiplayerInteractionAction
    {
        Observe,
        Interact,
        StoreInBag,
        FireEmoji,
        Drop,
        EndStage
    }

    public readonly struct MultiplayerInteractionPhase
    {
        public string Step { get; }
        public MultiplayerInteractionActor Actor { get; }
        public MultiplayerInteractionAction Action { get; }

        public MultiplayerInteractionPhase(
            string step,
            MultiplayerInteractionActor actor,
            MultiplayerInteractionAction action)
        {
            if (string.IsNullOrWhiteSpace(step))
            {
                throw new ArgumentException("Step is required.", nameof(step));
            }

            Step = step;
            Actor = actor;
            Action = action;
        }
    }

    public static class MultiplayerInteractionScenario
    {
        private static readonly IReadOnlyList<MultiplayerInteractionPhase> s_phases = Array.AsReadOnly(
            new[]
            {
                new MultiplayerInteractionPhase(
                    "exit-dedicated-spawn-check",
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionAction.Observe),
                new MultiplayerInteractionPhase(
                    "numeric-key-fire-host",
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionAction.FireEmoji),
                new MultiplayerInteractionPhase(
                    "numeric-key-fire-client",
                    MultiplayerInteractionActor.Client,
                    MultiplayerInteractionAction.FireEmoji),
                new MultiplayerInteractionPhase(
                    "numeric-key-fire-and-marker-check",
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionAction.Observe),
                new MultiplayerInteractionPhase(
                    "cooperative-carry-host-grab",
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionAction.Interact),
                new MultiplayerInteractionPhase(
                    "cooperative-carry-client-grab",
                    MultiplayerInteractionActor.Client,
                    MultiplayerInteractionAction.Interact),
                new MultiplayerInteractionPhase(
                    "cooperative-carry-quorum-check",
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionAction.Observe),
                new MultiplayerInteractionPhase(
                    "cooperative-carry-client-drop",
                    MultiplayerInteractionActor.Client,
                    MultiplayerInteractionAction.Drop),
                new MultiplayerInteractionPhase(
                    "cooperative-carry-loss-check",
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionAction.Observe),
                new MultiplayerInteractionPhase(
                    "bag-host-unheld-before-hold-threshold",
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionAction.StoreInBag),
                new MultiplayerInteractionPhase(
                    "bag-host-picked-with-e",
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionAction.Interact),
                new MultiplayerInteractionPhase(
                    "bag-host-stored-with-b",
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionAction.StoreInBag),
                new MultiplayerInteractionPhase(
                    "bag-client-warning-hud-and-speed",
                    MultiplayerInteractionActor.Client,
                    MultiplayerInteractionAction.Observe),
                new MultiplayerInteractionPhase(
                    "bag-client-picked-with-e",
                    MultiplayerInteractionActor.Client,
                    MultiplayerInteractionAction.Interact),
                new MultiplayerInteractionPhase(
                    "bag-client-over-capacity-held",
                    MultiplayerInteractionActor.Client,
                    MultiplayerInteractionAction.StoreInBag),
                new MultiplayerInteractionPhase(
                    "emoji-host-attached",
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionAction.Observe),
                new MultiplayerInteractionPhase(
                    "emoji-client-attached",
                    MultiplayerInteractionActor.Client,
                    MultiplayerInteractionAction.Observe),
                new MultiplayerInteractionPhase(
                    "stage-end-host-bag-cleared-wallet-preserved",
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionAction.EndStage),
                new MultiplayerInteractionPhase(
                    "stage-end-client-bag-cleared-wallet-preserved",
                    MultiplayerInteractionActor.Client,
                    MultiplayerInteractionAction.Observe)
            });

        public static IReadOnlyList<MultiplayerInteractionPhase> Phases => s_phases;
    }
}
