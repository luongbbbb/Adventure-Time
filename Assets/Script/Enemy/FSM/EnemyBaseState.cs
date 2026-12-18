using UnityEngine;

public abstract class EnemyBaseState
{
    protected EnemyBase enemy;
    protected EnemyStateMachine stateMachine;

    public EnemyBaseState(EnemyBase enemy, EnemyStateMachine stateMachine)
    {
        this.enemy = enemy;
        this.stateMachine = stateMachine;
    }

    public virtual void Enter() { }         // Gọi 1 lần khi bắt đầu vào State
    public virtual void LogicUpdate() { }   // Gọi mỗi frame trong Update()
    public virtual void PhysicsUpdate() { } // Gọi trong FixedUpdate()
    public virtual void Exit() { }          // Gọi 1 lần khi rời State
}