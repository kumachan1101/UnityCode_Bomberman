
using UnityEngine;
using System;
public interface IPlayerActionStrategy
{
    void UpdateStrategy(PlayerMovement playerMovement);
    void DropBom();
}

public abstract class BasePlayerActionStrategy : IPlayerActionStrategy
{
    private readonly Action requestDropBomAction;
    protected PlayerInput playerInput;

    protected BasePlayerActionStrategy(Action requestDropBomAction)
    {
        this.requestDropBomAction = requestDropBomAction;
        playerInput = new PlayerInput();
    }

    public abstract void UpdateStrategy(PlayerMovement playerMovement);
    
    public void DropBom()
    {
        requestDropBomAction?.Invoke();
    }
}



public class PlayerActionStrategy : BasePlayerActionStrategy
{
    public PlayerActionStrategy(Action requestDropBomAction) : base(requestDropBomAction)
    {
    }

    public override void UpdateStrategy(PlayerMovement playerMovement)
    {
        playerInput.UpdateInput();
        Vector3 direction = playerInput.GetMovementDirection();
        if (direction != Vector3.zero)
        {
            playerMovement.Move(direction);
        }
        else
        {
            playerMovement.MoveClear();
        }

        if (playerInput.IsInputActive(InputAction.Enter))
        {
            DropBom();
        }
    }
}


public class PlayerAction : MonoBehaviour
{
    private PlayerMovement playerMovement;
    private GameManager gameManager;

    protected PlayerBomToBomControl cPlayerBomToBomControl;
    protected IPlayerActionStrategy playerStrategy;

    public void Start()
    {
        cPlayerBomToBomControl = gameObject.AddComponent<PlayerBomToBomControl>();
        playerMovement = gameObject.AddComponent<PlayerMovement>();
        GameObject gameManagerObject = GameObject.Find("GameManager");
        gameManager = gameManagerObject != null ? gameManagerObject.GetComponent<GameManager>() : null;

        CreatePlayerStrategy();
    }

    protected virtual void CreatePlayerStrategy()
    {
        playerStrategy = new PlayerActionStrategy(cPlayerBomToBomControl.RequestDropBom);
    }

    protected virtual bool IsAvailable() => true;

    void Update()
    {
        if (!IsAvailable() || (gameManager != null && !gameManager.GetSetUp()))
        {
            if (playerMovement != null)
            {
                playerMovement.MoveClear();
            }
            return;
        }

        playerStrategy.UpdateStrategy(playerMovement);
    }

    public void DropBom()
    {
        if (IsAvailable()) playerStrategy?.DropBom();
    }
}
