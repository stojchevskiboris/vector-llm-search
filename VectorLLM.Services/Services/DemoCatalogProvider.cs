using VectorLLM.AI;

namespace VectorLLM.Services;

/// <summary>
/// Rich 24-film curated catalog for --demo mode, --verify tests, and graceful offline fallback
/// when SQL Server / Sakila is not running.
/// </summary>
public static class DemoCatalogProvider
{
    public static List<Film> CreateCatalog(Func<string, float[]>? embedder = null)
    {
        var films = new List<Film>
        {
            Make(1, "STARSHIP HORIZON", "2006", "PG-13", 128, 4.99m, "Sci-Fi",
                "A daring astronaut crew navigates a damaged starship across an uncharted galaxy while evading an alien armada.",
                ["Elena Vance", "Marcus Cole"]),
            Make(2, "NEBULA DRIFTER", "2006", "PG", 104, 2.99m, "Sci-Fi",
                "A lone space explorer discovers an ancient alien planet orbiting a dying star and uncovers a cosmic mystery.",
                ["Devon Brooks", "Aria Lin"]),
            Make(3, "CYBERNETIC PULSE", "2006", "R", 118, 4.99m, "Sci-Fi",
                "In a neon futuristic cyberpunk city, a rogue hacker uncovers a corporate conspiracy and fights to survive.",
                ["Kai Mercer", "Sora Sato"]),
            Make(4, "PARIS IN AUTUMN", "2006", "PG", 96, 0.99m, "Romance",
                "Two strangers meet on a rainy evening in Paris and share an unforgettable romantic weekend of love and music.",
                ["Claire Beaumont", "Julian Hart"]),
            Make(5, "WEDDING CRASH COURSE", "2006", "PG-13", 101, 2.99m, "Comedy",
                "A witty wedding planner falls in love with a quirky guest during a hilariously chaotic destination wedding.",
                ["Hannah Miles", "Leo Carter"]),
            Make(6, "COSMIC ROMANCE", "2006", "PG-13", 112, 2.99m, "Sci-Fi",
                "Aboard a luxury starship bound for Mars, a charming astronaut and a witty scientist find unexpected love.",
                ["Claire Beaumont", "Marcus Cole"]),
            Make(7, "THE LAUGH FACTORY", "2006", "PG", 88, 0.99m, "Comedy",
                "Three struggling stand-up comedians embark on an absurd cross-country road trip full of hilarious mishaps and satire.",
                ["Benny Park", "Tessa Ray"]),
            Make(8, "OFFICE CHAOS", "2006", "PG-13", 92, 0.99m, "Comedy",
                "A quirky team of coworkers pulls an absurd prank that spirals into a funny corporate comedy of errors.",
                ["Tessa Ray", "Owen Price"]),
            Make(9, "HAUNTED MANOR", "2006", "R", 98, 2.99m, "Horror",
                "A skeptical paranormal investigator spends one terrifying night inside a cursed manor haunted by vengeful ghosts.",
                ["Victor Thorne", "Nora Shaw"]),
            Make(10, "BLOOD MOON VAMPIRES", "2006", "NC-17", 115, 4.99m, "Horror",
                "A dark nightmare unfolds in a foggy mountain town when ancient vampires awaken under a cursed blood moon.",
                ["Victor Thorne", "Damien Cross"]),
            Make(11, "GHOSTLY GIGGLES", "2006", "PG", 86, 0.99m, "Comedy",
                "A bumbling ghost tries to scare a quirky family out of his haunted house, triggering hilarious slapstick comedy.",
                ["Benny Park", "Nora Shaw"]),
            Make(12, "SHADOW ASSASSIN", "2006", "R", 122, 4.99m, "Action",
                "A retired elite spy launches an explosive rescue mission with high-speed chases and intense martial arts combat.",
                ["Liam Steele", "Maya Sterling"]),
            Make(13, "VELOCITY CHASE", "2006", "PG-13", 106, 2.99m, "Action",
                "A fearless hero races against the clock in an action-packed battle to stop a runaway armored train.",
                ["Liam Steele", "Devon Brooks"]),
            Make(14, "MIDNIGHT HEIST", "2006", "R", 124, 4.99m, "Crime",
                "A master thief assembles an eccentric crew for an impossible casino robbery while a relentless detective closes in.",
                ["Julian Hart", "Maya Sterling"]),
            Make(15, "NOIR DETECTIVE", "2006", "R", 110, 2.99m, "Crime",
                "A hardened police detective investigates a tangled murder mystery and city-wide conspiracy in rain-slicked streets.",
                ["Damien Cross", "Elena Vance"]),
            Make(16, "PUPPY ADVENTURE", "2006", "G", 82, 0.99m, "Family",
                "A heartwarming animated adventure about a brave little dog and his animal friends finding their way back home.",
                ["Ruby Bell", "Sammy Reed"]),
            Make(17, "MAGIC TREEHOUSE QUEST", "2006", "G", 89, 0.99m, "Family",
                "Two curious kids discover a magical forest school filled with friendly creatures, friendship, and wonder.",
                ["Ruby Bell", "Owen Price"]),
            Make(18, "EMPIRE OF ROME", "2006", "R", 154, 4.99m, "Historical",
                "An epic historical war drama chronicling an ancient Roman general's struggle for honor against a corrupt emperor.",
                ["Marcus Cole", "Victor Thorne"]),
            Make(19, "KNIGHTS OF THE CROWN", "2006", "PG-13", 136, 2.99m, "Historical",
                "In medieval Europe, a young knight defends a besieged kingdom during a sweeping century-defining dynasty war.",
                ["Kai Mercer", "Hannah Miles"]),
            Make(20, "MIDNIGHT JAZZ CLUB", "2006", "PG", 102, 2.99m, "Music",
                "A passionate jazz pianist and an aspiring singer chase their dreams across smoky underground music clubs.",
                ["Aria Lin", "Leo Carter"]),
            Make(21, "BLUE PLANET OCEANS", "2006", "G", 78, 0.99m, "Documentary",
                "A breathtaking nature documentary exploring deep ocean wildlife, coral reefs, and scientific explorers at sea.",
                ["Narrator Morgan"]),
            Make(22, "DRAGONFIRE PROPHECY", "2006", "PG-13", 142, 4.99m, "Fantasy",
                "A reluctant wizard and an elf warrior embark on a mythic sword-and-sorcery quest to defeat an awakened dragon.",
                ["Sora Sato", "Devon Brooks"]),
            Make(23, "LOCKED ROOM TWIST", "2006", "R", 108, 2.99m, "Thriller",
                "Six strangers wake up trapped in a psychological survival game full of suspense, secrets, and a mind-bending twist.",
                ["Nora Shaw", "Kai Mercer"]),
            Make(24, "SILENT REDEMPTION", "2006", "PG-13", 119, 2.99m, "Drama",
                "An emotional drama following a grieving father rebuilding his life and finding redemption through his daughter's dreams.",
                ["Julian Hart", "Claire Beaumont"])
        };

        var fn = embedder ?? (text => EmbeddingEngine.DeterministicLocalEmbed(text));
        foreach (var film in films)
        {
            var vec = fn(film.BuildEmbeddingText(includeRichMetadata: true));
            film.embeddings = VectorMath.Encode(vec);
        }

        return films;
    }

    private static Film Make(
        int id,
        string title,
        string year,
        string rating,
        short length,
        decimal rate,
        string category,
        string description,
        string[] actors)
    {
        return new Film
        {
            film_id = id,
            title = title,
            release_year = year,
            rating = rating,
            length = length,
            rental_rate = rate,
            replacement_cost = 19.99m,
            rental_duration = 5,
            description = description,
            special_features = "Trailers,Behind the Scenes",
            Language = "English",
            Categories = [category],
            Actors = [.. actors]
        };
    }
}
