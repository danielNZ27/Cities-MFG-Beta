using Colossal.UI.Binding;
using Game;
using Game.SceneFlow;
using Game.UI;

namespace CitiesMFG
{
    internal partial class SetupMenuSystem : UISystemBase
    {
        private ValueBinding<bool> pending;
        internal static Mod Owner;

        protected override void OnCreate()
        {
            base.OnCreate();
            AddBinding(pending = new ValueBinding<bool>("CitiesMFG", "SetupPending", false));
            AddBinding(new TriggerBinding("CitiesMFG", "RestartForSetup", Restart));
        }

        protected override void OnUpdate()
        {
            base.OnUpdate();
            pending.Update(Owner != null && Owner.Components != null && Owner.Components.SetupAvailable);
        }

        private void Restart()
        {
            if (Owner != null && Owner.Components != null && Owner.Components.SetupAvailable &&
                GameManager.instance.gameMode == GameMode.MainMenu)
                Owner.ChangeComponents(true);
        }
    }
}
