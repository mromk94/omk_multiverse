using System;
using System.Collections.Generic;
using UnityEngine;

namespace OMK.Orientation
{
    /// <summary>
    /// Thin JNI bridge over android.hardware.SensorManager — no plugins,
    /// no external dependencies; Unity's AndroidJavaObject API only.
    /// Reads the four orientation-relevant sensors plus their accuracy
    /// statuses, and reports the ACTUAL hardware sensor list (the
    /// SensorManager ground truth — not SystemInfo guesses).
    ///
    /// Layout per source:
    ///   Rv       — TYPE_ROTATION_VECTOR (11): accel+mag+gyro fused,
    ///              north-referenced. values[0..3] = (x,y,z,w),
    ///              values[4] = heading accuracy (rad) when present.
    ///   GameRv   — TYPE_GAME_ROTATION_VECTOR (15): gyro-fused, NO north.
    ///   Accel    — TYPE_ACCELEROMETER (1): proper acceleration (up at rest).
    ///   Mag      — TYPE_MAGNETIC_FIELD (2): geomagnetic field, µT.
    ///   Gyro     — TYPE_GYROSCOPE (4): rad/s about device axes.
    ///
    /// All values are delivered in the Android device frame; axis
    /// conversion happens in OrientationFusion, never here. In the
    /// editor the bridge emits a simulated stream so the fusion path
    /// is exercised end to end.
    /// </summary>
    public sealed class AndroidSensorBridge
    {
        // android.hardware.Sensor type ids
        public const int TYPE_ACCELEROMETER = 1;
        public const int TYPE_MAGNETIC_FIELD = 2;
        public const int TYPE_GYROSCOPE = 4;
        public const int TYPE_ROTATION_VECTOR = 11;
        public const int TYPE_GAME_ROTATION_VECTOR = 15;
        // android.hardware.SensorManager accuracy statuses
        public const int ACC_UNRELIABLE = 0;
        public const int ACC_LOW = 1;
        public const int ACC_MEDIUM = 2;
        public const int ACC_HIGH = 3;
        // android.hardware.SensorManager delay presets
        const int SENSOR_DELAY_GAME = 1;

        /// <summary>Snapshot of one sensor's latest reading. Values are
        /// in the Android device frame; <see cref="UtcTicks"/> is the
        /// wall-clock arrival time for staleness checks.</summary>
        public struct Reading
        {
            public float[] Values;
            public long UtcTicks;      // DateTime.UtcNow.Ticks at arrival
            public int Accuracy;       // last SENSOR_STATUS_ACCURACY_*
            public bool Present;       // hardware present + listener live
        }

        readonly object _lock = new object();
        Reading _rv, _gameRv, _accel, _mag, _gyro;
        bool _running;
        bool _simulating;
        float _simStart;
        List<int> _reportedTypes = new List<int>();
        string _reportedNames = "";

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject _manager;
        SensorListener _listener;
        AndroidJavaObject _activity;

        sealed class SensorListener : AndroidJavaProxy
        {
            readonly AndroidSensorBridge _o;
            public SensorListener(AndroidSensorBridge o)
                : base("android.hardware.SensorEventListener") { _o = o; }

            // ReSharper disable once InconsistentNaming — JNI signature
            void onSensorChanged(AndroidJavaObject sensorEvent)
            {
                float[] v = sensorEvent.Get<float[]>("values");
                int type = sensorEvent.Get<AndroidJavaObject>("sensor")
                    .Call<int>("getType");
                _o.OnValues(type, v);
            }

            // ReSharper disable once InconsistentNaming — JNI signature
            void onAccuracyChanged(AndroidJavaObject sensor, int accuracy)
            {
                _o.OnAccuracy(sensor.Call<int>("getType"), accuracy);
            }
        }
#endif

        /// <summary>True while emitting a simulated stream (editor).</summary>
        public bool IsSimulating => _simulating;
        /// <summary>Editor only: turn the auto-rotating stream off when a
        /// test wants to drive injected readings exclusively.</summary>
        public bool SimStreamEnabled = true;
        /// <summary>True after a successful Start (or editor sim).</summary>
        public bool Running => _running || _simulating;

        /// <summary>Sensor type ids the SensorManager actually reports —
        /// ground truth for capability audits, empty before Start.</summary>
        public IReadOnlyList<int> ReportedSensorTypes => _reportedTypes;
        /// <summary>"type:name" pairs joined for the diagnostics screen.</summary>
        public string ReportedSensorNames => _reportedNames;

        /// <summary>Latest rotation-vector reading (xyzw + optional
        /// heading-accuracy element). Present=false until hardware answers.</summary>
        public Reading Rv { get { lock (_lock) return _rv; } }
        public Reading GameRv { get { lock (_lock) return _gameRv; } }
        /// <summary>Proper acceleration (up at rest) — negate for gravity.</summary>
        public Reading Accel { get { lock (_lock) return _accel; } }
        public Reading Mag { get { lock (_lock) return _mag; } }
        public Reading Gyro { get { lock (_lock) return _gyro; } }

        public void Start()
        {
            if (_running || _simulating) return;

            if (Application.isEditor)
            {
                _simulating = true;
                _simStart = Time.time;
                _reportedTypes = new List<int> { TYPE_ROTATION_VECTOR };
                _reportedNames = "11:sim-rotation-vector";
                return;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                _activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                _manager = _activity.Call<AndroidJavaObject>("getSystemService", "sensor");
                if (_manager == null) return;

                EnumerateSensors();
                _listener = new SensorListener(this);

                _rv.Present   = Register(TYPE_ROTATION_VECTOR);
                _gameRv.Present = Register(TYPE_GAME_ROTATION_VECTOR);
                _accel.Present = Register(TYPE_ACCELEROMETER);
                _mag.Present   = Register(TYPE_MAGNETIC_FIELD);
                _gyro.Present  = Register(TYPE_GYROSCOPE);
                _running = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Orientation] SensorManager bridge failed: " + e.Message);
            }
#endif
        }

        public void Stop()
        {
            _simulating = false;
            _running = false;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_manager != null && _listener != null)
            {
                try { _manager.Call("unregisterListener", _listener); }
                catch (Exception) { /* listener already gone */ }
            }
            _manager = null;
            _listener = null;
            _activity = null;
#endif
            _rv.Present = _gameRv.Present = _accel.Present = _mag.Present = _gyro.Present = false;
        }

        /// <summary>Display rotation 0–3 (portrait, landscape-left,
        /// upside-down, landscape-right). Editor/unknown → 0.</summary>
        public int DisplayRotation
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                try
                {
                    if (_activity == null) return 0;
                    var wm = _activity.Call<AndroidJavaObject>("getSystemService", "window");
                    var disp = wm.Call<AndroidJavaObject>("getDefaultDisplay");
                    return disp.Call<int>("getRotation");
                }
                catch (Exception) { return 0; }
#else
                return 0;
#endif
            }
        }

        /// <summary>Simulated stream: upright portrait pose, slowly
        /// rotating azimuth — same shape of data the hardware emits,
        /// so the whole provider pipeline runs unchanged in the editor.</summary>
        public void TickSimulation()
        {
            if (!_simulating || !SimStreamEnabled) return;
            float az = (Time.time - _simStart) * 10f;
            float rad = (360f - az) * Mathf.Deg2Rad; // spin about world up
            // q = qyaw ⊗ qpose — qyaw spins about world z (up),
            // qpose is the upright-facing-north pose: rotation about the
            // x axis +90° maps device y→world up, device z→world −north.
            // Product: (cy·px, sy·px, sy·pw, cy·pw) with px=pw=√2/2.
            float sy = Mathf.Sin(rad * 0.5f), cy = Mathf.Cos(rad * 0.5f);
            const float pq = 0.7071068f;
            var q = new float[] { cy * pq, sy * pq, sy * pq, cy * pq };
            long now = DateTime.UtcNow.Ticks;
            _rv = new Reading { Values = q, UtcTicks = now, Accuracy = ACC_HIGH, Present = true };
            _accel = new Reading { Values = new[] { 0f, 9.81f, 0f }, UtcTicks = now, Accuracy = ACC_HIGH, Present = true };
            _mag = new Reading { Values = new[] { 0f, 14f, -42f }, UtcTicks = now, Accuracy = ACC_MEDIUM, Present = true };
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        void EnumerateSensors()
        {
            _reportedTypes.Clear();
            var names = new System.Text.StringBuilder();
            try
            {
                var list = _manager.Call<AndroidJavaObject>("getSensorList", -1);
                int n = list.Call<int>("size");
                for (int i = 0; i < n; i++)
                {
                    var s = list.Call<AndroidJavaObject>("get", i);
                    int t = s.Call<int>("getType");
                    _reportedTypes.Add(t);
                    if (names.Length > 0) names.Append(", ");
                    names.Append(t).Append(':').Append(s.Call<string>("getName"));
                }
            }
            catch (Exception e)
            {
                names.Append("enum failed: ").Append(e.Message);
            }
            _reportedNames = names.ToString();
        }

        bool Register(int type)
        {
            var sensor = _manager.Call<AndroidJavaObject>("getDefaultSensor", type);
            if (sensor == null) return false;
            return _manager.Call<bool>("registerListener",
                _listener, sensor, SENSOR_DELAY_GAME);
        }

        void OnValues(int type, float[] v)
        {
            long now = DateTime.UtcNow.Ticks;
            lock (_lock)
            {
                switch (type)
                {
                    case TYPE_ROTATION_VECTOR:      _rv.Values = v; _rv.UtcTicks = now; break;
                    case TYPE_GAME_ROTATION_VECTOR: _gameRv.Values = v; _gameRv.UtcTicks = now; break;
                    case TYPE_ACCELEROMETER:        _accel.Values = v; _accel.UtcTicks = now; break;
                    case TYPE_MAGNETIC_FIELD:       _mag.Values = v; _mag.UtcTicks = now; break;
                    case TYPE_GYROSCOPE:            _gyro.Values = v; _gyro.UtcTicks = now; break;
                }
            }
        }

        void OnAccuracy(int type, int accuracy)
        {
            lock (_lock)
            {
                switch (type)
                {
                    case TYPE_ROTATION_VECTOR:      _rv.Accuracy = accuracy; break;
                    case TYPE_GAME_ROTATION_VECTOR: _gameRv.Accuracy = accuracy; break;
                    case TYPE_ACCELEROMETER:        _accel.Accuracy = accuracy; break;
                    case TYPE_MAGNETIC_FIELD:       _mag.Accuracy = accuracy; break;
                    case TYPE_GYROSCOPE:            _gyro.Accuracy = accuracy; break;
                }
            }
        }
#endif
    }
}
