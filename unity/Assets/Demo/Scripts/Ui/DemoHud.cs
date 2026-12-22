namespace HtnGraph.Demo.Ui
{
    using HtnGraph.Demo.Mechanics;
    using HtnGraph.Demo.World;
    using UnityEngine;

    /// <summary>Counters at the top centre: coins left in the level and the alarm state.</summary>
    public sealed class DemoHud : MonoBehaviour
    {
        [SerializeField]
        private CoinField _coins;

        [SerializeField]
        private AlarmService _alarm;

        private DemoUiSkin _skin;

        /// <summary>Sets the scene services; the builder calls it.</summary>
        /// <param name="coins">The coin field, or null.</param>
        /// <param name="alarm">The alarm, or null.</param>
        public void Configure(CoinField coins, AlarmService alarm)
        {
            _coins = coins;
            _alarm = alarm;
        }

        /// <summary>The counter text.</summary>
        /// <returns>Rich text.</returns>
        public string Text()
        {
            var coins = _coins != null ? _coins.ActiveCount : 0;
            var text = "COINS  " + DemoUiSkin.Paint(DemoUiSkin.Yellow, "<b>" + coins + "</b>");
            if (_alarm != null)
            {
                text += "     ALARM  " + (_alarm.IsRaised ? DemoUiSkin.Paint(DemoUiSkin.Orange, "<b>RAISED</b>") : DemoUiSkin.Paint(DemoUiSkin.Green, "<b>CALM</b>"));
            }

            return text;
        }

        private void OnDestroy()
        {
            _skin?.Dispose();
        }

        private void OnGUI()
        {
            if (_coins == null && _alarm == null)
            {
                return;
            }

            _skin ??= new DemoUiSkin();
            var content = new GUIContent(Text());
            var size = _skin.Tag.CalcSize(content);
            var width = size.x + 24f;
            GUI.Label(new Rect((Screen.width - width) / 2f, 12f, width, 28f), content, _skin.Tag);
        }
    }
}
