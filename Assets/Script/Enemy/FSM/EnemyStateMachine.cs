public class EnemyStateMachine
{
    public EnemyBaseState CurrentState { get; private set; }

    public void Initialize(EnemyBaseState startingState)
    {
        CurrentState = startingState;
        CurrentState.Enter();
    }

    public void ChangeState(EnemyBaseState newState)
    {
        if (CurrentState == newState || newState == null) return;

        CurrentState.Exit();
        CurrentState = newState;
        CurrentState.Enter();
    }
}