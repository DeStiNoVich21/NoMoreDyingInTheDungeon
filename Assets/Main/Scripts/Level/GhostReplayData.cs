using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Game.Level
{
    internal enum GhostEventKind : byte { Dash, Parry }

    internal readonly struct GhostPose
    {
        public readonly float Time;
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        public readonly bool Cut;

        public GhostPose(float time, Vector3 position, Quaternion rotation, bool cut = false)
        {
            Time = time;
            Position = position;
            Rotation = rotation;
            Cut = cut;
        }
    }

    internal readonly struct GhostEvent
    {
        public readonly float Time;
        public readonly GhostEventKind Kind;
        public readonly Vector3 Position;
        public readonly Vector3 Direction;

        public GhostEvent(float time, GhostEventKind kind, Vector3 position, Vector3 direction)
        {
            Time = time;
            Kind = kind;
            Position = position;
            Direction = direction;
        }
    }

    internal sealed class GhostReplayData
    {
        private const uint Magic = 0x3152474E; // NGR1
        private const int HeaderSize = 16;
        private const int PoseSize = 33;
        private const int EventSize = 29;
        internal const int MaxPoses = 500000;
        internal const int MaxEvents = 100000;

        public readonly float Duration;
        public readonly GhostPose[] Poses;
        public readonly GhostEvent[] Events;

        private GhostReplayData(float duration, GhostPose[] poses, GhostEvent[] events)
        {
            Duration = duration;
            Poses = poses;
            Events = events;
        }

        internal static GhostReplayData Load(string scene)
        {
            try
            {
                string path = FilePath(scene);
                if (!File.Exists(path)) return null;

                using var file = File.OpenRead(path);
                using var reader = new BinaryReader(file);
                if (reader.ReadUInt32() != Magic) throw new InvalidDataException("Unknown ghost format.");

                float duration = reader.ReadSingle();
                int poseCount = reader.ReadInt32();
                int eventCount = reader.ReadInt32();
                if (!Finite(duration) || duration <= 0f || poseCount < 2 || poseCount > MaxPoses ||
                    eventCount < 0 || eventCount > MaxEvents ||
                    file.Length != HeaderSize + (long)poseCount * PoseSize + (long)eventCount * EventSize)
                    throw new InvalidDataException("Invalid ghost header.");

                var poses = new GhostPose[poseCount];
                float previousTime = 0f;
                for (int i = 0; i < poseCount; i++)
                {
                    float time = ReadTime(reader, previousTime, duration);
                    Vector3 point = ReadVector(reader);
                    var rotation = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    float magnitude = Quaternion.Dot(rotation, rotation);
                    if (!Finite(magnitude) || magnitude < 0.5f || magnitude > 1.5f)
                        throw new InvalidDataException("Invalid ghost rotation.");

                    poses[i] = new GhostPose(time, point, rotation.normalized, reader.ReadBoolean());
                    previousTime = time;
                }

                if (poses[0].Time != 0f || poses[poseCount - 1].Time != duration)
                    throw new InvalidDataException("Ghost is missing its start or finish.");

                var events = new GhostEvent[eventCount];
                previousTime = 0f;
                for (int i = 0; i < eventCount; i++)
                {
                    float time = ReadTime(reader, previousTime, duration);
                    GhostEventKind kind = (GhostEventKind)reader.ReadByte();
                    if (kind != GhostEventKind.Dash && kind != GhostEventKind.Parry)
                        throw new InvalidDataException("Unknown ghost event.");

                    events[i] = new GhostEvent(time, kind, ReadVector(reader), ReadVector(reader));
                    previousTime = time;
                }

                return new GhostReplayData(duration, poses, events);
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Could not read the ghost for {scene}. {ex.Message}");
                return null;
            }
        }

        internal static bool SaveIfFaster(string scene, float duration, List<GhostPose> poses, List<GhostEvent> events)
        {
            string temporary = null;
            try
            {
                string path = FilePath(scene);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                GhostReplayData previous = Load(scene);
                if (previous != null && duration >= previous.Duration) return false;

                temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                using (var writer = new BinaryWriter(File.Create(temporary)))
                {
                    writer.Write(Magic);
                    writer.Write(duration);
                    writer.Write(poses.Count);
                    writer.Write(events.Count);
                    foreach (GhostPose pose in poses)
                    {
                        writer.Write(pose.Time);
                        WriteVector(writer, pose.Position);
                        writer.Write(pose.Rotation.x);
                        writer.Write(pose.Rotation.y);
                        writer.Write(pose.Rotation.z);
                        writer.Write(pose.Rotation.w);
                        writer.Write(pose.Cut);
                    }

                    foreach (GhostEvent evt in events)
                    {
                        writer.Write(evt.Time);
                        writer.Write((byte)evt.Kind);
                        WriteVector(writer, evt.Position);
                        WriteVector(writer, evt.Direction);
                    }
                }

                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Could not save the ghost for {scene}. {ex.Message}");
                return false;
            }
            finally
            {
                if (temporary != null && File.Exists(temporary))
                {
                    try { File.Delete(temporary); }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        Debug.LogWarning($"Could not remove the temporary ghost file. {ex.Message}");
                    }
                }
            }
        }

        private static string FilePath(string scene)
        {
            using SHA256 hash = SHA256.Create();
            string key = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(scene))).Replace("-", "");
            return Path.Combine(Application.persistentDataPath, "GhostReplays", key + ".ghost");
        }

        private static float ReadTime(BinaryReader reader, float previous, float duration)
        {
            float time = reader.ReadSingle();
            if (!Finite(time) || time < previous || time > duration)
                throw new InvalidDataException("Invalid ghost timestamp.");
            return time;
        }

        private static Vector3 ReadVector(BinaryReader reader)
        {
            var value = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            if (!Finite(value.x) || !Finite(value.y) || !Finite(value.z) || value.sqrMagnitude > 1e12f)
                throw new InvalidDataException("Invalid ghost position.");
            return value;
        }

        private static void WriteVector(BinaryWriter writer, Vector3 value)
        {
            writer.Write(value.x);
            writer.Write(value.y);
            writer.Write(value.z);
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
