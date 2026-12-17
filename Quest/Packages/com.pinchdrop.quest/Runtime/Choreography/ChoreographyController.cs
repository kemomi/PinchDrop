using System;
using System.Collections.Generic;
using UnityEngine;

namespace PinchDrop.Choreography
{
    /// <summary>
    /// Pickup/reveal state machine ported from upstream Choreography.swift.
    /// Pure logic: inputs are hand sample, phone pose, head pose and seed points; output is glow list.
    /// Visual rendering reads <see cref="Glow"/> from a renderer/particle system.
    /// </summary>
    public class ChoreographyController
    {
        private struct PhotoDot
        {
            public Vector2 Uv;
            public Color32 Color;
            public float Grain;
            public float Brightness;
            public Vector3 Landing;
            public bool StaysInHand;
        }

        private struct Scheduled
        {
            public PhotoDot Dot;
            public double Delay;
        }

        private struct Flying
        {
            public PhotoDot Dot;
            public PhonePose Phone;
            public double Born;
            public double Lifespan;
            public double Arrival => Born + Lifespan;
        }

        private readonly PhotoColorSampler _colors;
        private readonly List<Scheduled> _leftFirst = new List<Scheduled>();
        private readonly List<Scheduled> _rightFirst = new List<Scheduled>();
        private readonly List<Scheduled> _waiting = new List<Scheduled>();
        private readonly List<Flying> _flying = new List<Flying>();
        private readonly List<Flying> _caught = new List<Flying>();

        private int _nextDot;
        private bool _armed;
        private double? _start;
        private double _lastTracked = double.NegativeInfinity;
        private PalmPose? _palm;
        private Vector3 _palmOffset;
        private PhonePose? _source;
        private double _lastPhotoSeen = double.NegativeInfinity;
        private double? _receivedAt;
        private bool _peelFromRight;
        public Reveal? Reveal { get; private set; }
        public PhotoSurface? Surface { get; private set; }

        public bool IsTransferring => _start != null && _receivedAt == null && Reveal == null;
        public bool HasReceived => _receivedAt != null && Reveal == null;

        public ChoreographyController(PhotoColorSampler colors)
        {
            _colors = colors ?? throw new ArgumentNullException(nameof(colors));
            int particleColumns = Mathf.Max(1, Mathf.FloorToInt(ChoreographyConfig.MaxParticles / (float)ChoreographyConfig.PhotoRows));
            int aspectColumns = Mathf.Max(1, Mathf.RoundToInt(ChoreographyConfig.PhotoRows * _colors.Aspect));
            int columns = Mathf.Min(particleColumns, aspectColumns);
            var dots = new List<PhotoDot>();
            for (int i = 0; i < columns * ChoreographyConfig.PhotoRows; i++)
            {
                Vector2 cell = new Vector2(i % columns, i / columns);
                Vector2 jitter = new Vector2(Noise(i, 1) - 0.5f, Noise(i, 2) - 0.5f) * 0.32f;
                Vector2 uv = (cell + new Vector2(0.5f, 0.5f) + jitter) / new Vector2(columns, ChoreographyConfig.PhotoRows);
                Color32 color = _colors.Sample(uv.x, uv.y);
                float grain = Noise(i, 6);
                float brightness = (0.25f + 0.63f * Mathf.Sqrt(Luma(color))) * (0.63f + 0.37f * grain);
                Vector3 landing = GrainDirection(i) * (0.002f + 0.021f * Mathf.Sqrt(Noise(i, 10)));
                dots.Add(new PhotoDot
                {
                    Uv = uv,
                    Color = color,
                    Grain = grain,
                    Brightness = brightness,
                    Landing = landing,
                    StaysInHand = Noise(i, 15) < 1f / ChoreographyConfig.CollectEvery
                });
            }
            _leftFirst.AddRange(PeelOrder(dots, false));
            _rightFirst.AddRange(PeelOrder(dots, true));
        }

        public void Reset()
        {
            Cancel();
            Reveal = null;
            Surface = null;
            _armed = false;
            _lastTracked = double.NegativeInfinity;
            _lastPhotoSeen = double.NegativeInfinity;
            _palmOffset = Vector3.zero;
        }

        public List<Glow> Step(PinchSample? hand, PhonePose? phone, Quaternion headRotation,
                              Vector3 headPosition, IReadOnlyList<Vector3> samples, double now)
        {
            if (Reveal.HasValue && _palm.HasValue)
                return Glows(now, _palm.Value, Reveal.Value.Time);

            if (_start != null && now - _lastTracked > ChoreographyConfig.HandGrace)
            {
                Cancel();
                _armed = false;
            }

            CollectArrivals(now);

            if (hand.HasValue)
            {
                var sample = hand.Value;
                _lastTracked = now;
                if (sample.Palm.HasValue)
                {
                    if (sample.Gap.HasValue) _palmOffset = sample.Palm.Value.Center - sample.Center;
                    _palm = sample.Palm;
                }
                else
                {
                    _palm = new PalmPose
                    {
                        Center = sample.Center + _palmOffset,
                        Normal = _palm?.Normal ?? Vector3.up
                    };
                }

                if (sample.Gap.HasValue)
                {
                    float gap = sample.Gap.Value;
                    if (_start.HasValue)
                    {
                        if (gap >= ChoreographyConfig.PinchOut && now - _start.Value < ChoreographyConfig.MinimumHold)
                        {
                            Cancel();
                            _armed = true;
                        }
                    }
                    else if (gap >= ChoreographyConfig.PinchOut)
                    {
                        _armed = true;
                    }
                    else if (gap <= ChoreographyConfig.PinchIn && _armed && phone.HasValue)
                    {
                        _armed = false;
                        _start = now;
                        _lastPhotoSeen = now;
                        _source = phone;
                        bool peelFromRight = Vector3.Dot(sample.Center - phone.Value.Center, phone.Value.Right) >= 0f;
                        _peelFromRight = peelFromRight;
                        _waiting.Clear();
                        _waiting.AddRange(peelFromRight ? _rightFirst : _leftFirst);
                        _nextDot = 0;
                    }
                }
            }

            if (!_start.HasValue || !_palm.HasValue) return new List<Glow>();

            double age = now - _start.Value;
            if (_nextDot < _waiting.Count)
            {
                if (phone.HasValue)
                {
                    var current = phone.Value;
                    if (_source.HasValue && (_source.Value.AnchorId != current.AnchorId
                        || Vector3.Distance(_source.Value.Center, current.Center) > 0.08f
                        || Vector3.Dot(_source.Value.Right, current.Right) < 0.77f
                        || Vector3.Dot(_source.Value.Up, current.Up) < 0.77f))
                    {
                        Reset();
                        return new List<Glow>();
                    }
                    _source = current;
                    _lastPhotoSeen = now;
                }
                else if (now - _lastPhotoSeen > ChoreographyConfig.ImageGrace)
                {
                    Reset();
                    return new List<Glow>();
                }
            }

            if (_nextDot == _waiting.Count && _flying.Count == 0 && _receivedAt == null)
                _receivedAt = now;

            float? currentGap = hand?.Gap;
            if (_receivedAt.HasValue && now - _receivedAt.Value >= ChoreographyConfig.ReceiptPause
                && currentGap.HasValue && currentGap.Value >= ChoreographyConfig.PinchOut)
            {
                Reveal = PinchDrop.Choreography.Reveal.Create(_palm.Value.Center, headRotation, headPosition, samples, now);
                return Glows(now, _palm.Value, now);
            }

            if (_source.HasValue)
            {
                while (_nextDot < _waiting.Count && age >= _waiting[_nextDot].Delay)
                {
                    var cell = _waiting[_nextDot];
                    float transit = ChoreographyConfig.PhotoTransit
                        + 0.155f * cell.Dot.Grain + 0.045f * cell.Dot.Uv.y;
                    _flying.Add(new Flying
                    {
                        Dot = cell.Dot,
                        Phone = _source.Value,
                        Born = _start.Value + cell.Delay,
                        Lifespan = transit
                    });
                    _nextDot++;
                }
            }

            var result = Glows(now, _palm.Value);
            if (_source.HasValue && _nextDot < _waiting.Count)
            {
                float opacity = Smooth(0.025f, ChoreographyConfig.PhotoLock - 0.015f, (float)age) * 0.95f;
                if (opacity > 0f)
                {
                    for (int i = _nextDot; i < _waiting.Count; i++)
                    {
                        var cell = _waiting[i];
                        float pickup = 1f - Smooth(0f, 0.19f, (float)(cell.Delay - age));
                        Vector3 point = SourcePoint(_source.Value, cell.Dot.Uv);
                        result.Add(new Glow
                        {
                            Center = new Vector4(point.x, point.y, point.z, opacity),
                            Radius = PhotoDotRadius(_source.Value),
                            Color = cell.Dot.Color,
                            Softness = 0.36f,
                            Lift = pickup * cell.Dot.Brightness
                        });
                    }
                }
            }
            return result;
        }

        private List<Glow> Glows(double now, PalmPose palm, double? openedAt = null)
        {
            if (openedAt.HasValue && now - openedAt.Value >= ChoreographyConfig.SeedScatterSeconds)
                return new List<Glow>();

            var result = new List<Glow>(_flying.Count + _caught.Count);
            double age = now - (_start ?? now);
            float photoPhase = Mathf.Clamp01((float)(age - ChoreographyConfig.PhotoLock - ChoreographyConfig.PhotoPeel * 0.5f)
                                             / (ChoreographyConfig.PhotoTransit + 0.10f));

            foreach (var fly in _flying)
                result.Add(StreamGlow(fly, palm, now, photoPhase));

            float contact = _receivedAt.HasValue
                ? Smooth(0f, ChoreographyConfig.ReceiptPause, (float)(now - _receivedAt.Value))
                : 0f;

            foreach (var caught in _caught)
            {
                double releaseAge = openedAt.HasValue ? now - Math.Max(openedAt.Value, caught.Arrival) : 0;
                float progress = Mathf.Clamp01((float)(releaseAge / ChoreographyConfig.SeedScatterSeconds));
                if (progress >= 1f) continue;

                float held = Mathf.Max(0f, (float)(Math.Min(now, openedAt ?? now) - caught.Arrival));
                float settle = 0.56f + 0.44f * Mathf.Exp(-7f * held);
                Vector3 offset = PalmOffset(caught.Dot.Landing, palm.Normal) * settle * (1f - 0.28f * contact);
                float spread = Smooth(0f, 0.82f, progress);
                Vector3 direction = offset.sqrMagnitude > 0f ? offset.normalized : Vector3.up;
                Vector3 release = direction * spread * (0.029f + 0.065f * caught.Dot.Grain);
                float fade = (1f - progress) * (1f - progress);
                float brightness = caught.Dot.Brightness * (0.51f + 0.14f * (1f - Mathf.Exp(-4f * held))) * fade;
                result.Add(new Glow
                {
                    Center = new Vector4((palm.Center + offset + release).x, (palm.Center + offset + release).y, (palm.Center + offset + release).z, brightness),
                    Radius = PickupRadius(caught.Dot) * (1f + spread * 0.43f),
                    Color = caught.Dot.Color,
                    Softness = 0.44f,
                    Lift = 0.29f + spread * 0.22f,
                    Motion = direction
                });
            }
            return result;
        }

        private Glow StreamGlow(Flying fly, PalmPose palm, double now, float photoPhase)
        {
            float p = Mathf.Clamp01((float)((now - fly.Born) / fly.Lifespan));
            var dot = fly.Dot;
            float coherence = 0.96f - 0.62f * Smooth(0.83f, 1f, dot.Grain);
            float sync = Smooth(0.005f, 0.32f, p) * (1f - Smooth(0.63f, 1f, p)) * coherence;
            float phase = p + (photoPhase - p) * sync;
            float t = phase * phase * (3f - 2f * phase);
            float v = 1f - t;

            Vector3 origin = fly.Phone.Center + fly.Phone.Normal * ChoreographyConfig.SourceLift;
            Vector3 landing = palm.Center + PalmOffset(dot.Landing, palm.Normal);
            Vector3 toward = palm.Center - origin;
            Vector3 second = origin + toward * 0.19f + fly.Phone.Normal * 0.008f;
            Vector3 third = landing - toward * 0.21f + palm.Normal * 0.032f;
            Vector3 center = origin * (v * v * v) + second * (3f * v * v * t) + third * (3f * v * t * t) + landing * (t * t * t);

            float carry = 1f - Smooth(0.46f, 0.95f, t);
            float free = Smooth(0.12f, 0.54f, t);
            float scale = carry * (1f + 0.55f * free);
            float fold = Mathf.Sin(Mathf.PI * (1.2f * dot.Uv.x - 1.1f * dot.Uv.y - t));
            Vector3 local = SourcePoint(fly.Phone, dot.Uv) - origin;
            float ripple = Mathf.Sin(5.4f * dot.Uv.y - 4.6f * t + 1.5f * dot.Uv.x);
            Vector3 point = center + local * scale
                + fly.Phone.Right * (0.005f * ripple * free * carry)
                + fly.Phone.Normal * ((0.009f * fold + 0.005f * (dot.Grain - 0.5f)) * free * carry);

            float photoTone = 1f - Smooth(0.68f, 0.97f, t);
            float landFade = 1f - Smooth(0.80f, 1f, p);
            float handFade = dot.StaysInHand ? 0.70f + 0.30f * landFade : landFade;
            float opacity = (0.95f * photoTone + dot.Brightness * 0.72f * (1f - photoTone)) * handFade;
            float cellRadius = PhotoDotRadius(fly.Phone);
            float radius = cellRadius * (1f + 0.44f * free) * photoTone + PickupRadius(dot) * (1f - photoTone);
            float screenLight = dot.Brightness * (1f - Smooth(0f, 0.15f, p));

            Vector3 motion = landing - center;
            if (motion.sqrMagnitude > 1e-8f)
                motion.Normalize();
            else
                motion = palm.Normal;

            return new Glow
            {
                Center = new Vector4(point.x, point.y, point.z, opacity),
                Radius = radius,
                Color = dot.Color,
                Softness = 0.38f,
                Lift = screenLight + 0.20f * (1f - photoTone),
                Motion = motion
            };
        }

        private Vector3 SourcePoint(PhonePose phone, Vector2 uv)
        {
            return phone.Center + phone.Right * ((uv.x - 0.5f) * phone.Width)
                + phone.Up * ((0.5f - uv.y) * phone.Width / Mathf.Max(0.001f, phone.Aspect))
                + phone.Normal * ChoreographyConfig.SourceLift;
        }

        public PhotoSurface? PhotoSurface(PhonePose? phone, double now)
        {
            if (!phone.HasValue || !_start.HasValue) return null;

            var pose = phone.Value;
            float age = (float)(now - _start.Value);
            float settle = Smooth(0.025f, ChoreographyConfig.PhotoLock, age);
            float visibility = Reveal.HasValue
                ? 1f - Smooth(0f, 0.48f, (float)(now - Reveal.Value.Time))
                : 1f;
            if (settle * visibility <= 0.001f) return null;

            float phase = Mathf.Clamp01((age - ChoreographyConfig.PhotoLock) / ChoreographyConfig.PhotoPeel);
            float halfHeight = pose.Width * 0.5f / Mathf.Max(0.001f, pose.Aspect);
            return new PhotoSurface
            {
                Center = new Vector4(pose.Center.x, pose.Center.y, pose.Center.z, 1f),
                HalfRight = new Vector4(pose.Right.x * pose.Width * 0.5f, pose.Right.y * pose.Width * 0.5f, pose.Right.z * pose.Width * 0.5f, 0f),
                HalfUp = new Vector4(pose.Up.x * halfHeight, pose.Up.y * halfHeight, pose.Up.z * halfHeight, 0f),
                Peel = new Vector4(phase, _peelFromRight ? 1f : 0f, settle, visibility)
            };
        }

        private List<Scheduled> PeelOrder(List<PhotoDot> photo, bool fromRight)
        {
            var result = new List<Scheduled>(photo.Count);
            foreach (var dot in photo)
            {
                float u = fromRight ? 1f - dot.Uv.x : dot.Uv.x;
                float wave = 0.89f * u + 0.11f * dot.Uv.y + (dot.Grain - 0.5f) * 0.072f;
                result.Add(new Scheduled { Dot = dot, Delay = ChoreographyConfig.PhotoLock + ChoreographyConfig.PhotoPeel * Mathf.Min(1f, Mathf.Max(0f, wave)) });
            }
            result.Sort((a, b) => a.Delay.CompareTo(b.Delay));
            return result;
        }

        private void CollectArrivals(double now)
        {
            foreach (var fly in _flying)
            {
                if (fly.Arrival <= now && fly.Dot.StaysInHand && _caught.Count < ChoreographyConfig.SeedParticles)
                    _caught.Add(fly);
            }
            _flying.RemoveAll(fly => fly.Arrival <= now);
        }

        private void Cancel()
        {
            _start = null;
            _palm = null;
            _source = null;
            _receivedAt = null;
            _flying.Clear();
            _caught.Clear();
            _waiting.Clear();
            _nextDot = 0;
        }

        private float PhotoDotRadius(PhonePose phone)
        {
            return phone.Width / (ChoreographyConfig.PhotoRows * _colors.Aspect) * 0.84f;
        }

        private static float PickupRadius(PhotoDot dot)
        {
            return 0.00018f + (0.00087f - 0.00018f) * Mathf.Pow(dot.Grain, 3.25f);
        }

        private static Vector3 PalmOffset(Vector3 offset, Vector3 normal)
        {
            return offset - normal * (0.68f * Vector3.Dot(offset, normal));
        }

        private static float Smooth(float a, float b, float value)
        {
            float t = Mathf.Clamp01((value - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        private static float Luma(Color32 color)
        {
            Vector3 rgb = new Vector3(color.r, color.g, color.b) / 255f;
            return Vector3.Dot(rgb, new Vector3(0.2126f, 0.7152f, 0.0722f));
        }

        private static Vector3 GrainDirection(int i)
        {
            float angle = i * 2.39996323f;
            float z = 2f * (i * 0.61803399f % 1f) - 1f;
            float r = Mathf.Sqrt(Mathf.Max(0f, 1f - z * z));
            return new Vector3(r * Mathf.Cos(angle), z, r * Mathf.Sin(angle));
        }

        private static float Noise(int index, uint salt)
        {
            uint a = (uint)index * 2654435761u + salt * 2246822519u;
            a = (a ^ (a >> 16)) * 2246822519u;
            return ((a ^ (a >> 13)) & 0xffffu) / 65535f;
        }
    }
}
