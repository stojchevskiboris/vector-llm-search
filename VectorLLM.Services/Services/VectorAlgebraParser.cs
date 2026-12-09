using System.Text;
using VectorLLM.AI;
using VectorLLM.Models;

namespace VectorLLM.Services;

/// <summary>
/// Reusable parser and resolver for Vector Algebra ("Movie Math") expressions
/// combining catalog film titles and free-text concepts with + and - operators.
/// </summary>
public static class VectorAlgebraParser
{
    public static List<(float Weight, string Term)> ParseEquation(string input)
    {
        var result = new List<(float Weight, string Term)>();
        if (string.IsNullOrWhiteSpace(input)) return result;

        float currentSign = 1.0f;
        var buffer = new StringBuilder();

        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];
            bool isOperator = (c == '+' || c == '-') &&
                              (i == 0 || char.IsWhiteSpace(input[i - 1])) &&
                              (i + 1 < input.Length && (char.IsWhiteSpace(input[i + 1]) || input[i + 1] == '"'));

            if (isOperator)
            {
                Flush(buffer, currentSign, result);
                currentSign = c == '+' ? 1.0f : -0.85f;
            }
            else
            {
                buffer.Append(c);
            }
        }

        Flush(buffer, currentSign, result);
        return result;

        static void Flush(StringBuilder sb, float weight, List<(float, string)> list)
        {
            string term = sb.ToString().Trim().Trim('"', '\'');
            sb.Clear();
            if (!string.IsNullOrWhiteSpace(term))
            {
                list.Add((weight, term));
            }
        }
    }

    public static async Task<(List<VectorAlgebraTerm> Terms, List<ResolvedAlgebraOperand> Operands)> ResolveEquationAsync(
        FilmVectorIndex index,
        EmbeddingEngine embedder,
        string equation)
    {
        var parsed = ParseEquation(equation);
        var inputs = parsed.Select(p => new AlgebraOperandInput { Query = p.Term, Weight = p.Weight }).ToList();
        return await ResolveOperandsAsync(index, embedder, inputs);
    }

    public static async Task<(List<VectorAlgebraTerm> Terms, List<ResolvedAlgebraOperand> Operands)> ResolveOperandsAsync(
        FilmVectorIndex index,
        EmbeddingEngine embedder,
        IReadOnlyList<AlgebraOperandInput> inputs)
    {
        var terms = new List<VectorAlgebraTerm>();
        var operands = new List<ResolvedAlgebraOperand>();

        foreach (var input in inputs)
        {
            if (input.FilmId.HasValue && index.TryGetById(input.FilmId.Value, out var byId))
            {
                terms.Add(new VectorAlgebraTerm
                {
                    Label = byId.Film.title,
                    Weight = input.Weight,
                    NormalizedVector = byId.NormalizedVector,
                    SourceFilmId = byId.Film.film_id
                });
                operands.Add(new ResolvedAlgebraOperand
                {
                    Label = byId.Film.title,
                    Weight = input.Weight,
                    IsFilm = true,
                    SourceFilmId = byId.Film.film_id
                });
                continue;
            }

            if (string.IsNullOrWhiteSpace(input.Query))
                continue;

            string rawTerm = input.Query.Trim();
            var titleMatches = index.FindFilmsByTitle(rawTerm, limit: 3);
            var exactOrStrong = titleMatches.FirstOrDefault(m =>
                m.Film.title.Equals(rawTerm, StringComparison.OrdinalIgnoreCase) ||
                (rawTerm.Length >= 5 && m.Film.title.Contains(rawTerm, StringComparison.OrdinalIgnoreCase)));

            if (exactOrStrong is not null)
            {
                terms.Add(new VectorAlgebraTerm
                {
                    Label = exactOrStrong.Film.title,
                    Weight = input.Weight,
                    NormalizedVector = exactOrStrong.NormalizedVector,
                    SourceFilmId = exactOrStrong.Film.film_id
                });
                operands.Add(new ResolvedAlgebraOperand
                {
                    Label = exactOrStrong.Film.title,
                    Weight = input.Weight,
                    IsFilm = true,
                    SourceFilmId = exactOrStrong.Film.film_id
                });
            }
            else
            {
                var vec = await embedder.EmbedNormalizedAsync(rawTerm);
                terms.Add(new VectorAlgebraTerm
                {
                    Label = $"\"{rawTerm}\"",
                    Weight = input.Weight,
                    NormalizedVector = vec
                });
                operands.Add(new ResolvedAlgebraOperand
                {
                    Label = $"\"{rawTerm}\"",
                    Weight = input.Weight,
                    IsFilm = false,
                    SourceFilmId = null
                });
            }
        }

        return (terms, operands);
    }

    public static string FormatEquationSummary(IReadOnlyList<VectorAlgebraTerm> terms)
    {
        return string.Join(" ", terms.Select((t, i) =>
            $"{(i == 0 && t.Weight >= 0 ? "" : t.Weight >= 0 ? "+ " : "- ")}{t.Label}"));
    }
}
