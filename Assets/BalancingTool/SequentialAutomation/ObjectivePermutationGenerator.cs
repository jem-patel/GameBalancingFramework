using System.Collections.Generic;
using System.Linq;

public static class ObjectivePermutationGenerator
{
    public static List<List<T>> Generate<T>(IReadOnlyList<T> objectives)
    {
        if (objectives == null || objectives.Count == 0)
            return new List<List<T>>();

        return GenerateRecursive(objectives.ToList()).ToList();
    }

    private static IEnumerable<List<T>> GenerateRecursive<T>(List<T> remaining)
    {
        if (remaining.Count == 1)
        {
            yield return new List<T> { remaining[0] };
            yield break;
        }

        for (int i = 0; i < remaining.Count; i++)
        {
            T current = remaining[i];
            var rest = new List<T>(remaining);
            rest.RemoveAt(i);

            foreach (List<T> permutation in GenerateRecursive(rest))
            {
                permutation.Insert(0, current);
                yield return permutation;
            }
        }
    }
}
