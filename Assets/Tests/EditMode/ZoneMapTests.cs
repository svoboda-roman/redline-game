using System;
using NUnit.Framework;
using Redline.Core;
using UnityEngine;

namespace Redline.Tests
{
    /// <summary>Look zones (';zone' lines): parsing, lookup, and the story map's crypt / castle / meadow / cathedral split.</summary>
    public class ZoneMapTests
    {
        [Test]
        public void Parse_DefaultAndRectangles_FirstRectangleWins()
        {
            var zones = ZoneMap.Parse(new[] { ";zone meadow", ";zone crypt 0 0 9 9", ";zone castle 5 5 20 20", ";wrap" });
            Assert.AreEqual(WorldZone.Meadow, zones.Default);
            Assert.AreEqual(WorldZone.Crypt, zones.At(3, 4));
            Assert.AreEqual(WorldZone.Crypt, zones.At(9, 9), "bounds are inclusive");
            Assert.AreEqual(WorldZone.Castle, zones.At(10, 10));
            Assert.AreEqual(WorldZone.Meadow, zones.At(30, 4));
            Assert.AreEqual(WorldZone.Crypt, zones.At(9.9f, 0.2f), "world points use the cell they are in");
        }

        [Test]
        public void Parse_NoZoneLines_IsCastleEverywhere()
        {
            var zones = ZoneMap.Parse(new[] { ";wrap", ";wave grunt=1" });
            Assert.AreEqual(WorldZone.Castle, zones.Default);
            Assert.AreEqual(0, zones.RectCount);
            Assert.AreEqual(WorldZone.Castle, TileMap.Parse("#P..S#\n######").Zones.At(2, 1));
        }

        [Test]
        public void Parse_BadLines_Throw()
        {
            Assert.Throws<FormatException>(() => ZoneMap.Parse(new[] { ";zone swamp" }));
            Assert.Throws<FormatException>(() => ZoneMap.Parse(new[] { ";zone crypt 0 0 9" }));
            Assert.Throws<FormatException>(() => ZoneMap.Parse(new[] { ";zone crypt 9 0 0 9" }));
            Assert.Throws<FormatException>(() => ZoneMap.Parse(new[] { ";zone crypt a 0 9 9" }));
        }

        [Test]
        public void TileMap_ReadsZoneLines()
        {
            var map = TileMap.Parse(";zone crypt\n;zone meadow 3 0 5 1\n#P..S#\n######");
            Assert.AreEqual(WorldZone.Crypt, map.Zones.At(1, 1));
            Assert.AreEqual(WorldZone.Meadow, map.Zones.At(4, 1));
        }

        [Test]
        public void Story01_StartsInTheCrypt_ClimbsTheCastle_CrossesTheMeadow_AndMeetsBillInTheCathedral()
        {
            var map = TileMap.Parse(Resources.Load<TextAsset>("Story01").text);
            var story = map.Story;
            Assert.AreEqual(WorldZone.Crypt, map.Zones.At(map.PlayerStart.X, map.PlayerStart.Y), "start");
            Assert.AreEqual(WorldZone.Cathedral, map.Zones.At(story.Boss.Value.X, story.Boss.Value.Y), "Bill's arena");
            Assert.AreEqual(WorldZone.Castle, map.Zones.At(80, 40), "the tower climb");
            Assert.AreEqual(WorldZone.Meadow, map.Zones.At(300, 40), "the long hall with the lift");
        }

        [Test]
        public void EndlessMaps_EachHaveTheirOwnZone()
        {
            Assert.AreEqual(WorldZone.Castle, TileMap.Parse(Resources.Load<TextAsset>("City01B").text).Zones.Default);
            Assert.AreEqual(WorldZone.Crypt, TileMap.Parse(Resources.Load<TextAsset>("City02").text).Zones.Default);
            Assert.AreEqual(WorldZone.Meadow, TileMap.Parse(Resources.Load<TextAsset>("City01").text).Zones.Default);
            Assert.AreEqual(WorldZone.Castle, TileMap.Parse(Resources.Load<TextAsset>("Loop01").text).Zones.Default);
            Assert.AreEqual(WorldZone.Crypt, TileMap.Parse(Resources.Load<TextAsset>("Loop02").text).Zones.Default);
            Assert.AreEqual(WorldZone.Meadow, TileMap.Parse(Resources.Load<TextAsset>("Loop03").text).Zones.Default);
        }

        [Test]
        public void Landmarks_AreParsed_AndBadOnesThrow()
        {
            var zones = ZoneMap.Parse(new[] { ";zone castle", ";landmark tower 12 3", ";landmark Facade 40 5" });
            Assert.AreEqual(2, zones.Landmarks.Count);
            Assert.AreEqual(LandmarkKind.Tower, zones.Landmarks[0].Kind);
            Assert.AreEqual(12, zones.Landmarks[0].X);
            Assert.AreEqual(3, zones.Landmarks[0].Y);
            Assert.AreEqual(LandmarkKind.Facade, zones.Landmarks[1].Kind);
            Assert.Throws<FormatException>(() => ZoneMap.Parse(new[] { ";landmark windmill 1 1" }));
            Assert.Throws<FormatException>(() => ZoneMap.Parse(new[] { ";landmark tower 1" }));
            Assert.AreEqual(1, TileMap.Parse(";landmark tower 2 1\n#P..S#\n######").Zones.Landmarks.Count, "TileMap passes them on");
        }

        [Test]
        public void Tracker_ReportsTheStartZone_ThenOnlyRealEntries()
        {
            var tracker = new ZoneTracker(ZoneMap.Parse(new[] { ";zone castle", ";zone meadow 10 0 30 30" }));
            Assert.IsTrue(tracker.Update(5f, 1f), "the zone a level starts in is announced");
            Assert.AreEqual(WorldZone.Castle, tracker.Current);
            Assert.IsFalse(tracker.Update(6f, 1f), "same zone");
            Assert.IsFalse(tracker.Update(10.3f, 1f), "just over the border: not yet");
            Assert.IsFalse(tracker.Update(9.8f, 1f), "stepping back and forth on the border does not flip it");
            Assert.IsTrue(tracker.Update(11.5f, 1f), "a cell inside: entered");
            Assert.AreEqual(WorldZone.Meadow, tracker.Current);
            Assert.IsFalse(tracker.Update(12f, 1f));
            Assert.IsTrue(tracker.Update(8.5f, 1f), "and back");
            Assert.AreEqual(WorldZone.Castle, tracker.Current);
        }

        [Test]
        public void ZoneNames_EveryZoneHasATitle()
        {
            Assert.AreEqual("THE FORGOTTEN CRYPT", ZoneNames.Title(WorldZone.Crypt));
            Assert.AreEqual("THE HOLLOW CASTLE", ZoneNames.Title(WorldZone.Castle));
            Assert.AreEqual("MEADOW OF WHITE LILIES", ZoneNames.Title(WorldZone.Meadow));
            Assert.AreEqual("CATHEDRAL OF THE RED MOON", ZoneNames.Title(WorldZone.Cathedral));
        }

        [Test]
        public void Portals_FindDoorwaysAndShafts_ButNotWalls()
        {
            // Crypt (x 0..4) | castle: a doorway 2 high at x 5; a shaft up from the castle into the meadow (y >= 5) at x 5..7.
            var map = TileMap.Parse(string.Join("\n",
                ";zone castle", ";zone crypt 0 0 4 9", ";zone meadow 5 5 13 9",
                "##############",
                "#####...##...#",
                "#####...##...#",
                "#####...##...#",
                "#####...######",
                "#####.....####",
                "#P.......S...#",
                "#.........####",
                "##############"));
            var portals = ZonePortals.Find(map);
            Assert.AreEqual(2, portals.Count, string.Join(", ", portals));
            var door = portals.Find(p => p.Side);
            Assert.AreEqual(WorldZone.Crypt, door.Low);
            Assert.AreEqual(WorldZone.Castle, door.High);
            Assert.AreEqual(5, door.Line);
            Assert.AreEqual(1, door.Min);
            Assert.AreEqual(3, door.Max);
            var shaft = portals.Find(p => !p.Side);
            Assert.AreEqual(WorldZone.Castle, shaft.Low);
            Assert.AreEqual(WorldZone.Meadow, shaft.High);
            Assert.AreEqual(5, shaft.Line);
            Assert.AreEqual(5, shaft.Min);
            Assert.AreEqual(8, shaft.Max);
            Assert.AreEqual(0, ZonePortals.Find(TileMap.Parse("#P..S#\n######")).Count, "one zone: no borders");
        }

        [Test]
        public void Story01_BordersAreAGateAChuteAndAShaft_WithTheTowerAndCathedralFront()
        {
            var map = TileMap.Parse(Resources.Load<TextAsset>("Story01").text);
            var portals = ZonePortals.Find(map);
            Assert.AreEqual(1, portals.FindAll(p => p.Side && p.Low == WorldZone.Crypt && p.High == WorldZone.Castle).Count,
                "one crypt gate (the step in the doorway does not split it): " + string.Join(", ", portals));
            Assert.IsTrue(portals.Exists(p => !p.Side && p.Low == WorldZone.Meadow && p.High == WorldZone.Castle), "the chute down out of the castle");
            Assert.IsTrue(portals.Exists(p => !p.Side && p.Low == WorldZone.Meadow && p.High == WorldZone.Cathedral), "the shaft up to the cathedral");
            Assert.IsFalse(portals.Exists(p => p.Side && (p.Low == WorldZone.Meadow || p.High == WorldZone.Meadow)),
                "no doorway straight from castle walls into open meadow");
            Assert.IsTrue(map.Zones.Landmarks.Count >= 2);
            foreach (var l in map.Zones.Landmarks)
                Assert.AreEqual(WorldZone.Meadow, map.Zones.At(l.X, l.Y + 2), l.Kind + " stands behind the meadow hall");
        }

        [Test]
        public void ZoneArt_EveryZoneHasItsBackdropLayersAndTileTextures()
        {
            foreach (var folder in new[] { "castle", "crypt", "meadow", "cathedral" })
            foreach (var name in new[] { "far", "mid", "near", "front", "top", "trim", "hang" })
            {
                var tex = Resources.Load<Texture2D>("Art/Zones/" + folder + "/" + name);
                Assert.IsNotNull(tex, folder + "/" + name);
                Assert.AreEqual(FilterMode.Point, tex.filterMode, folder + "/" + name + " is crisp pixel art");
                Assert.AreEqual(TextureWrapMode.Repeat, tex.wrapMode, folder + "/" + name + " tiles");
            }
        }
    }
}
