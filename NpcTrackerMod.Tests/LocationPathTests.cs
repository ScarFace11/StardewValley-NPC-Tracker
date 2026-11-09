using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class LocationPathTests
    {
        private static Dictionary<string, List<string>> Graph() =>
            new Dictionary<string, List<string>>
            {
                ["Town"]     = new List<string> { "Saloon", "Beach" },
                ["Saloon"]   = new List<string> { "Town", "BackRoom" },
                ["BackRoom"] = new List<string> { "Saloon" },
                ["Beach"]    = new List<string> { "Town" },
                ["Island"]   = new List<string>()
            };

        [Fact]
        public void ShortestPath_SameNodeReturnsItself() =>
            Assert.Equal(new List<string> { "Town" },
                LocationPath.ShortestPath(Graph(), "Town", "Town"));

        [Fact]
        public void ShortestPath_DirectNeighbour() =>
            Assert.Equal(new List<string> { "Town", "Saloon" },
                LocationPath.ShortestPath(Graph(), "Town", "Saloon"));

        [Fact]
        public void ShortestPath_TwoHops() =>
            Assert.Equal(new List<string> { "Town", "Saloon", "BackRoom" },
                LocationPath.ShortestPath(Graph(), "Town", "BackRoom"));

        [Fact]
        public void ShortestPath_PrefersShorterRoute()
        {
            var graph = Graph();
            graph["Town"].Add("BackRoom");

            Assert.Equal(new List<string> { "Town", "BackRoom" },
                LocationPath.ShortestPath(graph, "Town", "BackRoom"));
        }

        [Fact]
        public void ShortestPath_NoRouteReturnsEmpty() =>
            Assert.Empty(LocationPath.ShortestPath(Graph(), "Town", "Island"));

        [Fact]
        public void ShortestPath_UnknownNodeReturnsEmpty() =>
            Assert.Empty(LocationPath.ShortestPath(Graph(), "Town", "Nowhere"));

        [Fact]
        public void ShortestPath_NullGraphReturnsEmpty() =>
            Assert.Empty(LocationPath.ShortestPath(null, "Town", "Saloon"));

        [Fact]
        public void ShortestPath_EmptyNamesReturnEmpty()
        {
            Assert.Empty(LocationPath.ShortestPath(Graph(), null, "Saloon"));
            Assert.Empty(LocationPath.ShortestPath(Graph(), "Town", ""));
        }
    }
}
