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
        public const int TYPE_GEOMAGNETIC_ROTATION_VECTOR = 20;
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
        Reading _rv, _gameRv, _geoRv, _accel, _mag, _gyro;
        volatile bool _running;
        volatile bool _started;
        bool _simulating;
        float _simStart;
        List<int> _reportedTypes = new List<int>();
        string _reportedNames = "";
        int _displayRotation;

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject _manager;
        List<SensorListener> _listeners = new List<SensorListener>(5);

        /// <summary>One listener PER sensor type — the callback already
        /// knows its type, so the hot path does a single array fetch and
        /// no reflective getType/field round-trips on the main thread.</summary>
        [UnityEngine.Scripting.Preserve]
        sealed class SensorListener : AndroidJavaProxy
        {
            readonly AndroidSensorBridge _o;
            readonly int _type;
            public SensorListener(AndroidSensorBridge o, int type)
                : base("android.hardware.SensorEventListener") { _o = o; _type = type; }

            // ReSharper disable once InconsistentNaming — JNI signature
            [UnityEngine.Scripting.Preserve]
            void onSensorChanged(AndroidJavaObject sensorEvent)
                => _o.OnValues(_type, sensorEvent.Get<float[]>("values"));

            // ReSharper disable once InconsistentNaming — JNI signature
            [UnityEngine.Scripting.Preserve]
            void onAccuracyChanged(AndroidJavaObject sensor, int accuracy)
                => _o.OnAccuracy(_type, accuracy);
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
        /// <summary>Geomagnetic rotation vector — accel+mag fused, north-
        /// referenced; present on gyro-less devices where RV/GameRV are not.</summary>
        public Reading GeoRv { get { lock (_lock) return _geoRv; } }
        /// <summary>Proper acceleration (up at rest) — negate for gravity.</summary>
        public Reading Accel { get { lock (_lock) return _accel; } }
        public Reading Mag { get { lock (_lock) return _mag; } }
        public Reading Gyro { get { lock (_lock) return _gyro; } }

        /// <summary>
        /// Starts sensor acquisition. On Android EVERY JNI/binder call runs
        /// on a background thread — a wedged vendor sensor HAL must never
        /// freeze app start (this used to run inside Awake). Listeners are
        /// registered with an explicit main-Looper Handler so events land
        /// on the main thread regardless of where registration happens.
        /// </summary>
        public void Start()
        {
            if (_running || _simulating || _started) return;

            if (Application.isEditor)
            {
                _simulating = true;
                _simStart = Time.time;
                _reportedTypes = new List<int> { TYPE_ROTATION_VECTOR };
                _reportedNames = "11:sim-rotation-vector";
                return;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            _started = true;
            var t = new System.Threading.Thread(WorkerStart)
            {
                IsBackground = true,
                Name = "OMK-SensorBridge"
            };
            t.Start();
#endif
        }

        public void Stop()
        {
            _simulating = false;
            _running = false;
            _started = false;
#if UNITY_ANDROID && !UNITY_EDITOR
            AndroidJavaObject m; List<SensorListener> ls;
            lock (_lock) { m = _manager; ls = _listeners; _manager = null; _listeners = new List<SensorListener>(5); }
            if (m != null && ls.Count > 0)
            {
                // unregisterListener is a binder call — keep it off the
                // main thread too (shutdown must never stall either).
                new System.Threading.Thread(() =>
                {
                    foreach (SensorListener l in ls)
                    {
                        try { m.Call("unregisterListener", l); }
                        catch (Exception) { /* listener already gone */ }
                    }
                }) { IsBackground = true }.Start();
            }
#endif
            _rv.Present = _gameRv.Present = _geoRv.Present = _accel.Present = _mag.Present = _gyro.Present = false;
        }

        /// <summary>Display rotation 0–3 (portrait, landscape-left,
        /// upside-down, landscape-right). Captured once at bridge start —
        /// the app is portrait-locked so it cannot change mid-session;
        /// cached so consumers never hit JNI per tick. Editor → 0.</summary>
        public int DisplayRotation => _displayRotation;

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
        /// <summary>All JNI acquisition — runs on a dedicated background
        /// thread. If the vendor sensor HAL wedges on a binder call, the
        /// game still boots and runs on the Unity-compass fallback.</summary>
        void WorkerStart()
        {
            try
            {
                var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                var manager = activity.Call<AndroidJavaObject>("getSystemService", "sensor");
                if (manager == null) return;

                // Events must land on a Looper thread — hand each listener
                // registration an explicit main-Looper Handler so delivery
                // is on the main thread no matter where we register.
                var looper = new AndroidJavaClass("android.os.Looper")
                    .CallStatic<AndroidJavaObject>("getMainLooper");
                var handler = new AndroidJavaObject("android.os.Handler", looper);

                EnumerateSensors(manager);
                CacheDisplayRotation(activity);

                var listeners = new List<SensorListener>(5);
                bool rv = Register(manager, listeners, handler, TYPE_ROTATION_VECTOR);
                bool geo = Register(manager, listeners, handler, TYPE_GEOMAGNETIC_ROTATION_VECTOR);
                bool gv = Register(manager, listeners, handler, TYPE_GAME_ROTATION_VECTOR);
                bool ac = Register(manager, listeners, handler, TYPE_ACCELEROMETER);
                bool mg = Register(manager, listeners, handler, TYPE_MAGNETIC_FIELD);
                bool gy = Register(manager, listeners, handler, TYPE_GYROSCOPE);

                lock (_lock)
                {
                    _rv.Present = rv; _gameRv.Present = gv; _geoRv.Present = geo;
                    _accel.Present = ac; _mag.Present = mg; _gyro.Present = gy;
                    _manager = manager; _listeners = listeners;
                }
                _running = true;
                Debug.Log("[Orientation] Sensor bridge live — inventory: " +
                    (_reportedNames.Length > 0 ? _reportedNames : "unknown"));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Orientation] SensorManager bridge failed: " + e.Message);
            }
        }

        void CacheDisplayRotation(AndroidJavaObject activity)
        {
            try
            {
                var wm = activity.Call<AndroidJavaObject>("getSystemService", "window");
                var disp = wm.Call<AndroidJavaObject>("getDefaultDisplay");
                _displayRotation = disp.Call<int>("getRotation");
            }
            catch (Exception) { _displayRotation = 0; }
        }

        void EnumerateSensors(AndroidJavaObject manager)
        {
            var types = new List<int>();
            var names = new System.Text.StringBuilder();
            try
            {
                var list = manager.Call<AndroidJavaObject>("getSensorList", -1);
                int n = list.Call<int>("size");
                // Paranoid bound: a corrupt HAL reporting a garbage size
                // must not spin JNI calls forever.
                n = Mathf.Min(n, 64);
                for (int i = 0; i < n; i++)
                {
                    var s = list.Call<AndroidJavaObject>("get", i);
                    int t = s.Call<int>("getType");
                    types.Add(t);
                    if (names.Length > 0) names.Append(", ");
                    names.Append(t).Append(':').Append(s.Call<string>("getName"));
                }
            }
            catch (Exception e)
            {
                names.Append("enum failed: ").Append(e.Message);
            }
            _reportedTypes = types;
            _reportedNames = names.ToString();
        }

        bool Register(AndroidJavaObject manager, List<SensorListener> listeners,
            AndroidJavaObject handler, int type)
        {
            try
            {
                var sensor = manager.Call<AndroidJavaObject>("getDefaultSensor", type);
                if (sensor == null) return false;
                var listener = new SensorListener(this, type);
                if (!manager.Call<bool>("registerListener",
                        listener, sensor, SENSOR_DELAY_GAME, handler))
                    return false;
                listeners.Add(listener);
                return true;
            }
            catch (Exception)
            {
                return false;   // one missing/failed sensor never blocks the rest
            }
        }

        void OnValues(int type, float[] v)
        {
            long now = DateTime.UtcNow.Ticks;
            lock (_lock)
            {
                switch (type)
                {
                    case TYPE_ROTATION_VECTOR:      _rv.Values = v; _rv.UtcTicks = now; break;
                    case TYPE_GEOMAGNETIC_ROTATION_VECTOR: _geoRv.Values = v; _geoRv.UtcTicks = now; break;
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
                    case TYPE_GEOMAGNETIC_ROTATION_VECTOR: _geoRv.Accuracy = accuracy; break;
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
