using System;
using System.Collections.Generic;
using System.Text;
using PinchDrop.Choreography;
using PinchDrop.Core;
using PinchDrop.PlatformAdapters.Manual;
using PinchDrop.PlatformAdapters.Meta;
using PinchDrop.PlatformAdapters.Stub;
using PinchDrop.Rendering;
using PinchDrop.XR;
using NUnit.Framework;
using UnityEngine;

namespace PinchDrop.Tests
{
    /// <summary>Editor-side checks for pure ported logic. Run from Unity Test Runner.</summary>
    public class PureLogicTests
    {
        [Test]
        public void SceneEntry_UsesRequestedLanguageTitle()
        {
            var entry = new SceneEntry
            {
                title = "中文标题",
                titleEN = "English Title"
            };

            Assert.AreEqual("中文标题", entry.DisplayTitle(AppLanguage.Chinese));
            Assert.AreEqual("English Title", entry.DisplayTitle(AppLanguage.English));
        }

        [Test]
        public void Config_GestureAndRevealConstantsArePositive()
        {
            Assert.Greater(ChoreographyConfig.PinchOut, ChoreographyConfig.PinchIn);
            Assert.Greater(ChoreographyConfig.RevealSeconds, 0f);
            Assert.Greater(ChoreographyConfig.WorldPointBudget, 0);
            Assert.Greater(ChoreographyConfig.SeedParticles, 0);
        }

        [Test]
        public void PhonePose_PreservesCenterWidthAndAspect()
        {
            var pose = new Pose(new Vector3(1f, 2f, 3f), Quaternion.identity);
            var phone = PhonePose.FromPose(pose, new Vector3(0f, 0f, 10f), 0.069f, "test", false, 1.5f);

            Assert.AreEqual(new Vector3(1f, 2f, 3f), phone.Center);
            Assert.AreEqual(0.069f, phone.Width, 1e-6f);
            Assert.AreEqual(1.5f, phone.Aspect, 1e-6f);
            Assert.AreEqual("test", phone.AnchorId);
        }

        [Test]
        public void MetaImageAdapter_KeepsSceneIdAndPendingConfirmation()
        {
            var adapter = new MetaImageTrackingAdapter();
            adapter.RegisterReference(null, 0.069f, "test");
            adapter.Observe(Pose.identity, 0.069f, "test", 0.0, 0.0);

            Assert.AreEqual("test", adapter.AnchorId);
            Assert.IsFalse(adapter.IsTracked);
        }

        [Test]
        public void MetaImageAdapter_ConfirmsTrackingAfterStableObservationWindow()
        {
            var adapter = new MetaImageTrackingAdapter();
            adapter.RegisterReference(null, 0.069f, "test");
            adapter.Observe(Pose.identity, 0.069f, "test", 0.0, 0.0);
            Assert.IsFalse(adapter.IsTracked);

            adapter.Observe(Pose.identity, 0.069f, "test", 0.05, 0.05);
            adapter.Observe(Pose.identity, 0.069f, "test", 0.10, 0.10);
            Assert.IsFalse(adapter.IsTracked);

            adapter.Observe(Pose.identity, 0.069f, "test", 0.15, 0.15);
            Assert.IsTrue(adapter.IsTracked);
            Assert.AreEqual(0.069f, adapter.TrackedWidth, 1e-6f);

            adapter.Clear();
            Assert.IsFalse(adapter.IsTracked);
        }

        [Test]
        public void ManualImageAdapter_StoresReferenceIdentityAndWidth()
        {
            var adapter = new ManualForwardImageTrackingAdapter();
            adapter.RegisterReference(null, 0.069f, "scene");

            Assert.AreEqual("scene", adapter.AnchorId);
            Assert.AreEqual(0.069f, adapter.TrackedWidth, 1e-6f);
            Assert.IsFalse(adapter.IsTracked);
        }

        [Test]
        public void PlyWriter_RoundtripsPositionOpacityScaleAndRotation()
        {
            var source = new SplatPoint
            {
                Position = new Vector3(1f, 2f, 3f),
                Color = new Color32(120, 180, 220, 255),
                Opacity = 0.7f,
                Scale = new Vector3(0.1f, 0.2f, 0.3f),
                Rotation = Quaternion.identity
            };

            var bytes = SplatPlyWriter.Write(new List<SplatPoint> { source });
            var parsed = GaussianSplatLoader.ParsePly(bytes);

            Assert.AreEqual(1, parsed.Count);
            Assert.AreEqual(new Vector3(1f, -2f, 3f), parsed[0].Position);
            Assert.AreEqual(source.Color, parsed[0].Color);
            Assert.AreEqual(0.7f, parsed[0].Opacity, 1e-4f);
            Assert.AreEqual(source.Scale.x, parsed[0].Scale.x, 1e-4f);
            Assert.AreEqual(source.Scale.y, parsed[0].Scale.y, 1e-4f);
            Assert.AreEqual(source.Scale.z, parsed[0].Scale.z, 1e-4f);
            Assert.AreEqual(source.Rotation, parsed[0].Rotation);
        }

        [Test]
        public void Loader_ParsesLegacyEncodedSplatRecord()
        {
            var bytes = new byte[32];
            BitConverter.GetBytes(1f).CopyTo(bytes, 0);
            BitConverter.GetBytes(2f).CopyTo(bytes, 4);
            BitConverter.GetBytes(3f).CopyTo(bytes, 8);
            bytes[12] = 120;
            bytes[13] = 180;
            bytes[14] = 220;
            bytes[15] = 178;
            BitConverter.GetBytes(0.1f).CopyTo(bytes, 16);
            BitConverter.GetBytes(0.2f).CopyTo(bytes, 20);
            BitConverter.GetBytes(0.3f).CopyTo(bytes, 24);
            bytes[28] = 129;
            bytes[29] = 128;
            bytes[30] = 128;
            bytes[31] = 128;

            var points = GaussianSplatLoader.Load(bytes, ".splat", 100);

            Assert.AreEqual(1, points.Count);
            Assert.AreEqual(new Vector3(1f, -2f, 3f), points[0].Position);
            Assert.AreEqual(178f / 255f, points[0].Opacity, 1e-4f);
            Assert.AreEqual(0.1f, points[0].Scale.x, 1e-4f);
            Assert.AreEqual(0.2f, points[0].Scale.y, 1e-4f);
            Assert.AreEqual(0.3f, points[0].Scale.z, 1e-4f);
            Assert.AreEqual(Quaternion.identity, points[0].Rotation);
        }

        [Test]
        public void QuestImageAdapter_KeepsMetaAndManualAdapters()
        {
            var adapter = new QuestImageTrackingAdapter();
            adapter.RegisterReference(null, 0.069f, "scene");

            Assert.IsNotNull(adapter.Meta);
            Assert.AreEqual("scene", adapter.AnchorId);
            adapter.Clear();
        }

        [Test]
        public void Probe_UsesManualImageFallbackOutsideQuest()
        {
            PlatformProbe.Probe(out _, out var image, out _);

            Assert.IsInstanceOf<ManualForwardImageTrackingAdapter>(image);
        }

        [Test]
        public void StubHandAdapter_ReportsHandSideAndSuppressionState()
        {
            var hand = new StubHandTrackingAdapter();

            Assert.AreEqual(PinchHandSide.None, hand.ActiveHandSide);
            Assert.IsFalse(hand.IsGestureSuppressed);

            hand.SetGestureSuppressed(true);
            Assert.IsTrue(hand.IsGestureSuppressed);
        }

        [Test]
        public void CsvWriter_ProducesSplatxrCompatibleColumns()
        {
            var source = new SplatPoint
            {
                Position = new Vector3(1f, 2f, 3f),
                Color = new Color32(120, 180, 220, 255),
                Opacity = 0.7f,
                Scale = new Vector3(0.1f, 0.2f, 0.3f),
                Rotation = Quaternion.identity
            };

            string csv = System.Text.Encoding.UTF8.GetString(SplatCsvWriter.Write(new List<SplatPoint> { source }));
            string[] lines = csv.Split(new[] { '\r', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);

            Assert.AreEqual(2, lines.Length);
            Assert.AreEqual(13, lines[0].Split(',').Length);
            string[] values = lines[1].Split(',');
            Assert.AreEqual(13, values.Length);
            foreach (string value in values)
                Assert.IsTrue(float.IsFinite(float.Parse(value, System.Globalization.CultureInfo.InvariantCulture)));
        }

        [Test]
        public void SceneLibrary_PrefersDecodableSplatOverSog()
        {
            const string manifest = "[{\"id\":\"sog\",\"title\":\"Sog\",\"photo\":\"p.jpg\",\"model\":\"Autumn.sog\"}," +
                                    "{\"id\":\"splat\",\"title\":\"Splat\",\"photo\":\"p.jpg\",\"model\":\"World.splat\"}]";
            var library = new SceneLibrary();
            library.LoadFromBytes(Encoding.UTF8.GetBytes(manifest));

            Assert.AreEqual("splat", library.FirstUsableScene.id);
        }

        [Test]
        public void Bridge_AppliesClampedUserScaleToSceneMatrix()
        {
            var source = Matrix4x4.TRS(new Vector3(1f, 2f, 3f), Quaternion.identity, new Vector3(2f, 2f, 2f));
            Matrix4x4 scaled = SplatRendererBridge.ApplyUserScale(source, 2f);

            SplatRendererBridge.DecomposeMatrix(scaled, out Vector3 position, out Quaternion rotation, out Vector3 scale);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), position);
            Assert.AreEqual(Quaternion.identity, rotation);
            Assert.AreEqual(new Vector3(4f, 4f, 4f), scale);
        }

        [Test]
        public void GlowRenderer_AppendsOnlyFiniteGlowPoints()
        {
            var white = new Color32(255, 255, 255, 255);
            var glows = new List<Glow>
            {
                new Glow { Center = new Vector4(1f, 2f, 3f, 0.5f), Color = white },
                new Glow { Center = new Vector4(float.NaN, 0f, 0f, 1f), Color = white }
            };

            var vertices = new List<Vector3>();
            var colors = new List<Color32>();
            GlowPointRenderer.AppendGlows(glows, vertices, colors);

            Assert.AreEqual(1, vertices.Count);
            Assert.AreEqual(1, colors.Count);
            Assert.AreEqual(127, colors[0].a);
        }

        [Test]
        public void PhotoSurface_IsNullBeforeExperienceStarts()
        {
            var sampler = new PhotoColorSampler(null);
            var controller = new ChoreographyController(sampler);
            var pose = new Pose(Vector3.zero, Quaternion.identity);
            var phone = PhonePose.FromPose(pose, Vector3.forward, 0.069f, "test", false, 1.5f);

            Assert.IsNull(controller.PhotoSurface(phone, 0.0));
        }

        [Test]
        public void Loader_ParsesAsciiGaussianPlyHeaderAndVertex()
        {
            string ply = string.Join("\n",
                "ply",
                "format ascii 1.0",
                "element vertex 1",
                "property float x",
                "property float y",
                "property float z",
                "property float f_dc_0",
                "property float f_dc_1",
                "property float f_dc_2",
                "property float opacity",
                "property float scale_0",
                "property float scale_1",
                "property float scale_2",
                "property float rot_0",
                "property float rot_1",
                "property float rot_2",
                "property float rot_3",
                "end_header",
                "1 -2 3 0 0 0 0 0 0 0 0 0 0 1");

            var points = GaussianSplatLoader.ParsePly(Encoding.UTF8.GetBytes(ply));

            Assert.AreEqual(1, points.Count);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), points[0].Position);
            Assert.Greater(points[0].Opacity, 0f);
        }

        [Test]
        public void CompletionMask_TargetsOnlyNearSideAndAddsFartherPoints()
        {
            var pixels = new Color32[32*32];
            var map = new float[pixels.Length];
            for (int i=0;i<map.Length;i++)
            {
                pixels[i]=new Color32(120,100,80,255);
                map[i]=i%32<16 ? 0 : 1;
            }
            var layer = new OcclusionLayer(pixels,32,32,map,32,32);
            Assert.Greater(layer.Masked,0);
            Assert.Less(layer.Masked,512*512/2);
            var points = new List<SplatPoint>();
            int count = layer.Append(points,new float[512*512*3],1);
            Assert.Greater(count,0);
            Assert.IsTrue(points.TrueForAll(g => g.Position.x>0 && g.Position.z>0 && g.PhotoUV==Vector2.zero));
        }

        [Test]
        public void DepthGaussians_BackProjectAndPreserveCameraFraming()
        {
            var photo = new Texture2D(2,2);
            try
            {
                photo.SetPixels(new[] { Color.red, Color.red, Color.blue, Color.blue });
                photo.Apply();
                var input = DepthGaussians.Input(photo,2,2);
                Assert.Less(input[0], input[2], "model reads top row first");
                var points = DepthGaussians.Build(photo,new float[] { 1,1,0,0 },2,2);
                Assert.LessOrEqual(points.Count, DepthGaussians.Budget);
                var bottom = points[0];
                var top = points[points.Count-1];
                Assert.Less(top.Position.z,bottom.Position.z);
                Assert.AreEqual(-bottom.Position.x/(DepthGaussians.Distance+bottom.Position.z),
                    top.Position.x/(DepthGaussians.Distance+top.Position.z),1e-5f);
                Assert.IsTrue(points.TrueForAll(g => g.Scale.z > 0 && g.Scale.z < g.Scale.x));
                Assert.Throws<ArgumentException>(() => DepthGaussians.Build(photo,new float[4],2,2));
                Assert.Throws<ArgumentException>(() => DepthGaussians.Build(photo,new float[] {1,0,float.NaN,0},2,2));
            }
            finally { UnityEngine.Object.DestroyImmediate(photo); }
        }

        [Test]
        public void SinglePhotoGenerator_RespectsBudgetAndCreatesDepth()
        {
            var photo = new Texture2D(4, 2, TextureFormat.RGBA32, false);
            try
            {
                var pixels = new Color[8];
                for (int index = 0; index < pixels.Length; index++)
                    pixels[index] = index < 4 ? Color.red : Color.cyan;
                photo.SetPixels(pixels);
                photo.Apply();

                List<SplatPoint> points = SinglePhotoSplatGenerator.Generate(photo, 8, 1f, 0.25f);

                Assert.AreEqual(8, points.Count);
                Assert.IsTrue(points.TrueForAll(point => point.Position.z <= 0f));
                Assert.IsTrue(points.Exists(point => point.Position.z < -0.01f));
                Assert.IsTrue(points.TrueForAll(point => point.Scale.x > 0f && point.Scale.y > 0f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(photo);
            }
        }

        [Test]
        public void SinglePhotoGenerator_CentreHasMoreReliefThanCornerForUniformColour()
        {
            Color sample = new Color(0.5f, 0.5f, 0.5f, 1f);

            float centre = SinglePhotoSplatGenerator.EstimateDepth01(sample, sample, 0.5f, 0.5f);
            float corner = SinglePhotoSplatGenerator.EstimateDepth01(sample, sample, 0f, 0f);

            Assert.Greater(centre, corner);
        }

        [Test]
        public void SinglePhotoGenerator_GridNeverExceedsPointBudget()
        {
            SinglePhotoSplatGenerator.ComputeGridDimensions(4032, 3024, 14000, out int width, out int height);

            Assert.Greater(width, height);
            Assert.Greater(width, 0);
            Assert.Greater(height, 0);
            Assert.LessOrEqual(width * height, 14000);
        }
    }
}
