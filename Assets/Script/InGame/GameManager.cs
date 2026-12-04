using InGame.Player;
using UnityEngine;

namespace InGame
{
    public class GameManager : SingletonMonoBehaviour<GameManager>
    {
        private PlayerStatus _status;
        // Status‚ª—v‹‚³‚ê‚½“_‚Å‰Šú‰»‚·‚é
        public PlayerStatus Status
        {
            get
            {
                if (_status == null)
                {
                    _status = new PlayerStatus();
                }

                return _status;
            }
        }
    }
}
