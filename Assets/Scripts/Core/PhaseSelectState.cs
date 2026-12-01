using UnityEngine;

/// <summary>Estado inicial da série: o jogador escolhe em qual das 3 fases quer jogar a melhor de 3.</summary>
public class PhaseSelectState : GameState
{
    public PhaseSelectState(GameStateMachine mm) : base(mm) { }
    public override GameStateId Id { get { return GameStateId.PhaseSelect; } }
    public override void Enter() { m.OnEnterPhaseSelect(); }
}
