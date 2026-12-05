public class Explosion_NotGround : Explosion_Base
{
    protected override void hide()
    {
        if (gameObject.activeInHierarchy)
            cExplosionManager.EnqueueObject(gameObject);
    }
}
