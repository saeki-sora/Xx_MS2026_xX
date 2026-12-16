using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MS2026.GripInputBridge.Transports
{
    /// <summary>
    /// 実機センサーの代わりに、キーボードのホールド操作で握力を模擬するトランスポート。
    /// 設計書 8.1〜8.2 参照（デフォルトキー割当: P1=スペース, P2=W, P3=O, P4=P）。
    /// P1 はスペース（2026-12-16、キーボードでの操作をスペースにそろえた。ネット対戦では各PCの自分が P1 なので、どのPCでもスペース）。
    /// P2〜P4 は1台で4人分を試すときだけ使う。
    /// キーを押している間は値が上昇し、離すと一定速度で減衰する。
    /// 速さはどちらも 1秒に 15（0↔1 が約 0.07 秒）。本物のセンサーと同じく、押せばすぐ握った・離せばすぐ離したになり、
    /// トンと押すたびに「にぎにぎ」1回になる（2026-12-16。前は 3 / 1.5 で、普通の押し方では歯みがきタイムで数えられなかった）。
    /// （ON=1/OFF=0 にはせず、ごく短い上がり下がりは残す）。
    /// </summary>
    public sealed class SimulatedGripTransport : IGripTransport
    {
        public const int PlayerCount = 4;

        /// <summary>デフォルトキー割当（設計書 8.2 の Q を、P1 だけスペースに変えた）。</summary>
        public static readonly Key[] DefaultKeyBindings = { Key.Space, Key.W, Key.O, Key.P };

        private const float DefaultRiseSpeedPerSecond = 15f;
        private const float DefaultDecaySpeedPerSecond = 15f;

        private readonly Key[] _keyBindings;
        private readonly float _riseSpeedPerSecond;
        private readonly float _decaySpeedPerSecond;
        private readonly float[] _values;
        private readonly bool[] _connected;
        private readonly int[] _lastUpdatedFrame;
        private readonly GripWaveformPreset[] _presets;
        private readonly float[] _presetElapsedSeconds;

        public event Action<int> OnConnected;
        public event Action<int> OnDisconnected;

        public SimulatedGripTransport(
            Key[] keyBindings = null,
            float riseSpeedPerSecond = DefaultRiseSpeedPerSecond,
            float decaySpeedPerSecond = DefaultDecaySpeedPerSecond)
        {
            _keyBindings = keyBindings ?? DefaultKeyBindings;
            _riseSpeedPerSecond = riseSpeedPerSecond;
            _decaySpeedPerSecond = decaySpeedPerSecond;

            _values = new float[_keyBindings.Length];
            _lastUpdatedFrame = new int[_keyBindings.Length];
            _connected = new bool[_keyBindings.Length];
            _presets = new GripWaveformPreset[_keyBindings.Length];
            _presetElapsedSeconds = new float[_keyBindings.Length];
            for (var i = 0; i < _connected.Length; i++)
            {
                _connected[i] = true;
            }
        }

        /// <summary>
        /// 波形プリセットを設定する。設計書 8.3 参照。<see cref="GripWaveformPreset.None"/> 以外を指定すると、
        /// そのプレイヤーはキーボード入力を無視してプリセットの波形を自動再生する。
        /// </summary>
        public void SetPreset(int playerIndex, GripWaveformPreset preset)
        {
            if (!IsValidIndex(playerIndex))
            {
                return;
            }

            _presets[playerIndex] = preset;
            _presetElapsedSeconds[playerIndex] = 0f;
        }

        /// <summary>現在そのプレイヤーに設定されている波形プリセット。</summary>
        public GripWaveformPreset GetPreset(int playerIndex)
        {
            return IsValidIndex(playerIndex) ? _presets[playerIndex] : GripWaveformPreset.None;
        }

        public bool IsConnected(int playerIndex)
        {
            return IsValidIndex(playerIndex) && _connected[playerIndex];
        }

        public float GetRawValue(int playerIndex)
        {
            if (!IsValidIndex(playerIndex))
            {
                return 0f;
            }

            UpdateIfNeeded(playerIndex);
            return _values[playerIndex];
        }

        /// <summary>
        /// 診断・会場運営フォールバック用。特定プレイヤーを疑似的に「未接続」にする。
        /// （Phase 3 で実機切断が起きた際、スタッフがこのシミュレータへ切り替えるユースケースを想定）
        /// </summary>
        public void SetConnected(int playerIndex, bool connected)
        {
            if (!IsValidIndex(playerIndex) || _connected[playerIndex] == connected)
            {
                return;
            }

            _connected[playerIndex] = connected;
            if (connected)
            {
                OnConnected?.Invoke(playerIndex);
            }
            else
            {
                OnDisconnected?.Invoke(playerIndex);
            }
        }

        private bool IsValidIndex(int playerIndex)
        {
            return playerIndex >= 0 && playerIndex < _keyBindings.Length;
        }

        private void UpdateIfNeeded(int playerIndex)
        {
            var frame = Time.frameCount;
            if (_lastUpdatedFrame[playerIndex] == frame)
            {
                // 同一フレーム内で複数回呼ばれても二重に加算しない。
                return;
            }

            _lastUpdatedFrame[playerIndex] = frame;

            if (_presets[playerIndex] != GripWaveformPreset.None)
            {
                _presetElapsedSeconds[playerIndex] += Time.deltaTime;
                _values[playerIndex] = GripWaveformPresetMath.Evaluate(_presets[playerIndex], _presetElapsedSeconds[playerIndex]);
                return;
            }

            var keyboard = Keyboard.current;
            var isHeld = _connected[playerIndex] && keyboard != null && keyboard[_keyBindings[playerIndex]].isPressed;

            _values[playerIndex] = GripSimulationMath.StepValue(
                _values[playerIndex],
                isHeld,
                Time.deltaTime,
                _riseSpeedPerSecond,
                _decaySpeedPerSecond);
        }
    }
}
