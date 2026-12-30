namespace Omnigrave.Games.KeyForge;

/// <summary>The table of one duel: the layout of the pack (client/skin.json), with places for prophecies and Archon Powers when a deck has them.</summary>
static class Layout
{
    static readonly Dictionary<(string, int, int), J> Made = [];

    public static async Task<J> Load() => Clear(await Content.Json(Catalog.Game, "client/skin.json"));

    /// <summary>On an upright phone the hand would cover the names under the lowest piles: there they stand over them.</summary>
    static J Clear(J skin)
    {
        if (skin["touch"]["tall"] is not { None: false } tall) return skin;
        var zones = tall["zones"];
        (string, object)[] up = [.. new[] { "deck", "discard", "purged", "archives" }.Where(zones.Has).Select(id => (id, (object)Copy(zones[id], ("above", true))))];
        return J.Of(Copy(skin, ("touch", Copy(skin["touch"], ("tall", Copy(tall, ("zones", Copy(zones, up))))))));
    }

    public static J For(J skin, Board b)
    {
        var prophecies = b.Sides.Max(s => (s.Prophecies.Count + 1) / 2);
        var power = b.Sides.Any(s => s.Power is not null) ? 1 : 0;
        if (prophecies + power == 0) return skin;
        var key = (skin["card"].Raw + skin["zones"].Raw.Length, prophecies, power);
        return Made.TryGetValue(key, out var had) ? had : Made[key] = J.Of(Wide(skin, prophecies, power));
    }

    static Body Copy(J j, params (string Name, object Value)[] with)
    {
        var b = new Body();
        foreach (var (name, value) in j.Pairs) b[name] = value;
        foreach (var (name, value) in with) b[name] = value;
        return b;
    }

    /// <summary>The new places stand between the purged pile and the artifacts, which give way.</summary>
    static Body Wide(J skin, int prophecies, int power)
    {
        var zones = skin["zones"];
        J At(string id) => zones.First(z => z["id"].Str == id);
        var (purged, things) = (At("purged"), At("artifacts"));
        const float step = 1.13f;
        var places = prophecies + power;
        var (left, row) = (purged["x"].F, purged["row"].F);
        var end = things["x"].F + things["slots"].Int * things["pitch"].F / 2;
        var start = left + places * step + skin["grid"]["size"].F * .717f / 2 + .22f;
        var slots = (int)((end - start) / 1.35f);
        List<object> all = [];
        foreach (var z in zones) all.Add(z["id"].Str == "artifacts" ? Copy(z, ("x", (start + end) / 2), ("slots", slots), ("pitch", (end - start) / slots)) : z);
        void Beside(string id, string name, int first, int count)
        {
            if (count > 0) all.Add(new Body { ["id"] = id, ["name"] = name, ["side"] = "player", ["draw"] = "row", ["x"] = left + (first + (count - 1) / 2f + 1) * step, ["row"] = row, ["slots"] = count, ["pitch"] = step });
        }
        Beside("prophecies", "Prophecies", 0, prophecies);
        Beside("power", "Power", prophecies, power);
        var skinned = Copy(skin, ("zones", all));
        if (skin.Has("touch")) skinned["touch"] = Touch(skin["touch"], prophecies, power);
        return skinned;
    }

    /// <summary>On a phone or tablet: held upright above the purged pile and across from it, sideways beside it.</summary>
    static Body Touch(J touch, int prophecies, int power)
    {
        static Body Over(J layout, params (string, object)[] zones) => Copy(layout, ("zones", Copy(layout["zones"], zones)));
        var (tall, low) = (touch["tall"], touch["low"]);
        var places = prophecies + power;
        // Three cards need the corner of the card being played.
        var full = places > 2;
        var corner = tall["zones"]["purged"];
        var side = corner["x"].F;
        const float row = 2.52f, small = .46f;
        List<(string, object)> up =
        [
            ("prophecies", new Body { ["row"] = row, ["size"] = small, ["x"] = prophecies == 1 ? side : 0, ["slots"] = prophecies, ["pitch"] = -2 * side }),
            ("power", new Body { ["row"] = full ? corner["row"].F : row, ["size"] = full ? corner["size"].F : small, ["x"] = -side }),
        ];
        if (full) up.Add(("play", new Body { ["x"] = 0, ["row"] = 4.16f, ["size"] = .36f }));

        var (purged, things) = (low["zones"]["purged"], low["zones"]["artifacts"]);
        const float step = 1.12f;
        var (left, line, size) = (purged["x"].F, purged["row"].F, purged["size"].F);
        var start = left + places * step + .62f;
        var room = things["x"].F + things["slots"].Int * things["pitch"].F / 2 - start;
        var slots = (int)(room / 1.12f);
        return Copy(touch, ("tall", Over(tall, [.. up])), ("low", Over(low,
            ("artifacts", Copy(things, ("x", start + room / 2), ("slots", slots), ("pitch", room / slots))),
            ("prophecies", new Body { ["row"] = line, ["size"] = size, ["x"] = left + (prophecies + 1) / 2f * step, ["slots"] = prophecies, ["pitch"] = step }),
            ("power", new Body { ["row"] = line, ["size"] = size, ["x"] = left + places * step }))));
    }

    /// <summary>What is written at each place: a row's name, a pile's name and count, which prophecies are active. Mine is the viewer's side.</summary>
    public static IEnumerable<(string Zone, bool Mine, int Index, string Text)> Written(J skin, Board b, int me)
    {
        foreach (var s in b.Sides)
            foreach (var z in skin["zones"])
            {
                var (id, slots) = (z["id"].Str, z["slots"].IntOr(1));
                if (Board.Piles.FirstOrDefault(p => p.Id == id).Name is { } pile) yield return (id, s.Seat == me, 0, $"{pile} {s.Count(id)}");
                else if (id == "prophecies")
                {
                    var own = s.ProphecyCards().ToList();
                    for (var i = 0; i < slots; i++) yield return (id, s.Seat == me, i, i < own.Count && own[i].Up.Active ? "Active" : "Prophecy");
                }
                // A full row needs the room of its name for what is written at its cards.
                else if (id is "power" || id is "battleline" && s.Creatures.Count < slots || id is "artifacts" && s.Artifacts.Count < slots) yield return (id, s.Seat == me, 0, z["name"].Str);
            }
    }
}
