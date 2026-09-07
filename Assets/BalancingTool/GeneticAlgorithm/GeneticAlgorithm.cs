using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static GA_Balancer;

public class GeneticAlgorithm<T>
{

# region fields
    public List<DNA<T>> m_Population { get; private set; }
    public int m_Generation { get; private set; }
    public float m_MutationRate { get; private set; }
    public int m_PopulationSize { get; private set; }
    private System.Random m_Random;
    public float m_EvaluationSum { get; private set; }
    public float m_BestEvaluationScore { get; private set; }
    public T[] m_BestGenes { get; private set; }
    public float m_LastEvaluationScore { get; private set; }
    public T[] m_LastGenes { get; private set; }
    public int m_Elitism { get; private set; }
    private List<DNA<T>> m_ElitePopulation = new List<DNA<T>>();
    public List<DNA<T>> m_concurrentRunPopulation = new List<DNA<T>>();
    private DNA<T> currentDNA;
    private int m_DNASize;
    private Func<int, bool, bool, T> m_GetRandomGene;

    public int repeatRunMax = 5;
    public int repeatRunCounter = 0;
    public bool completedBalancing;

    public GA_Balancer ga_Balancer;
    public bool checkSequenceObjectiveState;
    public DNA<T> GetCurrentDNA() => currentDNA;
    public DNA<T> initialDNA;
    public DNA<T> SuccessfulDNA { get; private set; }

    private readonly List<DNA<T>> dnaPool = new();
    #endregion

    public GeneticAlgorithm(
        int populationSize,
        int dnaSize,
        System.Random random,
        Func<int, bool, bool, T> GetRandomGene,
        int elitism,
        GA_Balancer gaBalancer,
        float mutationRate = 0.01f)
    {
        ga_Balancer = gaBalancer;
        InitialseValues();

        m_Generation = 1;
        m_PopulationSize = populationSize;
        m_MutationRate = mutationRate;
        m_Elitism = elitism;
        m_DNASize = dnaSize;
        m_GetRandomGene = GetRandomGene;
        m_Random = random;

        m_IsInvalidZero = (index, value) =>
        {
            var tuple = ga_Balancer.balancerManager.combinedIndexs[index];
            int groupIdx = tuple._2;
            int itemIdx = tuple._3;
            var item = ga_Balancer.balancerConfiguration.balancerConfigItemGroupData[groupIdx].balancerConfigItemData[itemIdx];
            return !(item.MinBound == 0f && item.MaxBound == 0f);
        };

        m_Population = new List<DNA<T>>();
        m_ElitePopulation = new List<DNA<T>>();
        m_BestGenes = new T[dnaSize];
        m_BestEvaluationScore = 0;

        LazyInitalise();
    }

    private void LazyInitalise()
    {
        currentDNA = CreateNewDNA(false);
        ga_Balancer.balancerManager.LoadSceneValuesIntoDNA(currentDNA);

        initialDNA = (DNA<T>)currentDNA.Clone();

        m_Population.Clear();
        m_ElitePopulation.Clear();
        m_concurrentRunPopulation.Clear();
    }

    private Func<int, float, bool> m_IsInvalidZero;

    private List<List<DNA<T>>> cachedSpecies;
    float avgEvaluationScore = 0f;
    float evaluationScoreGap = 0f;

    // Population members are added only after they have been evaluated
    public void InitializePopulation()
    {
        m_Population.Clear();
        m_ElitePopulation.Clear();
    }

    public void NewGeneration()
    {
        ga_Balancer.gatherResults = true;
        EnableObjectiveItems();
        m_concurrentRunPopulation.Clear();

        bool usePareto = ga_Balancer != null && ga_Balancer.IsPareto;
        var evaluatedPopulation = GetEvaluatedPopulation(usePareto);

        // Grow the population with evaluated random candidates before relying
        // heavily on selection. This avoids selecting zero-evaluationScore placeholders.
        if (evaluatedPopulation.Count == 0)
        {
            currentDNA = CreateNewDNA(true);
            m_Generation++;
            return;
        }

        if (usePareto)
        {
            var fronts = BuildParetoFronts(evaluatedPopulation);
            foreach (var front in fronts)
                ComputeCrowdingDistance(front);

            var parentPool = fronts
                .SelectMany(front => front)
                .OrderBy(ind => ind.ParetoRank)
                .ThenByDescending(ind => ind.CrowdingDistance)
                .Take(Math.Max(2, Math.Min(m_Elitism, evaluatedPopulation.Count)))
                .ToList();

            if (parentPool.Count == 1)
            {
                currentDNA = (DNA<T>)parentPool[0].Clone();
                currentDNA.Mutation(m_MutationRate);
            }
            else
            {
                var p1 = TournamentSelectionPareto(parentPool);
                var p2 = TournamentSelectionPareto(parentPool);
                currentDNA = p1.Crossover(p2);
                currentDNA.Mutation(m_MutationRate);
            }

            m_Generation++;
            return;
        }

        evaluatedPopulation.Sort(CompareDNA);
        m_BestEvaluationScore = evaluatedPopulation[0].m_evaluationScore;
        AdjustMutationRate();
        HandleStagnation();
        m_LastEvaluationScore = m_BestEvaluationScore;

        int eliteCount = Math.Min(m_Elitism, evaluatedPopulation.Count);
        var elites = evaluatedPopulation.Take(eliteCount).ToList();
        m_ElitePopulation.Clear();
        m_ElitePopulation.AddRange(elites);

        cachedSpecies = SpeciatePopulation();
        avgEvaluationScore = lastAvgEvaluationScore;
        evaluationScoreGap = m_BestEvaluationScore - avgEvaluationScore;

        // Until there are at least two evaluated parents, mutate the best evaluated candidate or introduce a random candidate
        if (evaluatedPopulation.Count < 2)
        {
            currentDNA = (DNA<T>)evaluatedPopulation[0].Clone();
            currentDNA.Mutation(m_MutationRate);
            m_Generation++;
            return;
        }

        var strategy = DecideStrategy(evaluationScoreGap);
        switch (strategy)
        {
            case Strategy.Mutation:
                currentDNA = (DNA<T>)elites[0].Clone();
                currentDNA.Mutation(m_MutationRate);
                break;

            case Strategy.Crossover:
                PerformCrossover(cachedSpecies);
                break;

            case Strategy.NewDNA:
            case Strategy.StagnationReset:
                currentDNA = CreateNewDNA(true);
                stagnationCounter = 0;
                break;
        }

        m_Generation++;
    }

    private List<DNA<T>> GetEvaluatedPopulation(bool usePareto)
    {
        if (m_Population == null)
            return new List<DNA<T>>();

        int expectedObjectiveCount = GetEnabledObjectiveCount();

        return m_Population
            .Where(dna => dna != null)
            .Where(dna => !usePareto ||
                (dna.Objectives != null &&
                 dna.Objectives.Count == expectedObjectiveCount &&
                 expectedObjectiveCount > 0))
            .ToList();
    }

    private int GetEnabledObjectiveCount()
    {
        return balancerConfiguration.balancerConfigObjectiveItemGroupData
            .SelectMany(group => group.balancerConfigObjectiveItemData)
            .Count(item => item.enabled);
    }

    private enum Strategy
    {
        Mutation,
        Crossover,
        NewDNA,
        StagnationReset
    }


    private Strategy DecideStrategy(float evaluationScoreGap)
    {
        if (stagnationCounter >= StagnationThreshold)
            return Strategy.StagnationReset;

        if (evaluationScoreGap < 0.05f)
            return Strategy.NewDNA;
        else if (evaluationScoreGap > 0.2f)
            return Strategy.Crossover;
        else
            return Strategy.Mutation;
    }

    private int stagnationCounter = 0;
    private const int StagnationThreshold = 10;

    private void HandleStagnation()
    {
        if (Mathf.Abs(m_BestEvaluationScore - m_LastEvaluationScore) < 0.0001f)
            stagnationCounter++;
        else
            stagnationCounter = 0;
    }


    private void PerformCrossover(List<List<DNA<T>>> species)
    {
        int eliteCount = Math.Min(m_Elitism, m_Population.Count);

        if (eliteCount >= 2)
        {
            var specie = species != null && species.Count > 0
                ? SelectSpecie(species)
                : null;

            if (specie == null || specie.Count < 2)
            {
                DNA<T> fallback = m_ElitePopulation
                    .OrderByDescending(dna => dna.m_evaluationScore)
                    .FirstOrDefault();

                if (fallback != null)
                {
                    Debug.LogWarning("Specie underpopulated for crossover. Mutating best elite instead.");
                    currentDNA = (DNA<T>)fallback.Clone();
                    currentDNA.Mutation(m_MutationRate);
                }
                else
                {
                    Debug.LogWarning("No evaluated elite available for crossover fallback. Creating random DNA.");
                    currentDNA = CreateNewDNA(true);
                }

                return;
            }

            m_EvaluationSum = specie.Sum(dna => dna.m_evaluationScore);

            (DNA<T> parent1, DNA<T> parent2) = ChooseParents(specie);

            DNA<T> child = parent1.Crossover(parent2);
            child.Mutation(m_MutationRate);

            currentDNA = child;
        }
        else
        {
            currentDNA = CreateNewDNA(true);
        }
    }

    public DNA<T> CreateNewDNA(bool shouldGenerateNewGenes)
    {
        currentDNA = new DNA<T>(
                  m_DNASize,
                  m_Random,
                  m_GetRandomGene,
                  0f,
                  m_IsInvalidZero,
                  shouldGenerateNewGenes);

        return currentDNA;
    }

    private List<DNA<T>> SelectSpecie(List<List<DNA<T>>> species)
    {
        if (species == null || species.Count == 0)
            throw new Exception("No species available");

        return species[m_Random.Next(species.Count)]; // Randomly select a species
    }

    private List<List<DNA<T>>> SpeciatePopulation()
    {
        List<List<DNA<T>>> species = new List<List<DNA<T>>>();

        if (m_ElitePopulation == null || m_ElitePopulation.Count == 0)
        {
            return species; // Return empty species list if theres no population
        }

        // Dynamically adjust threshold based on evaluationScore spread
        float evaluationScoreVariance = CalculateEvaluationScoreVariance(m_ElitePopulation);
        float threshold = Math.Max(0.1f, evaluationScoreVariance * 0.7f); // loosen a litttle

        foreach (var dna in m_ElitePopulation)
        {
            bool addedToSpecies = false;

            foreach (var group in species)
            {
                if (group.Count > 0 && Math.Abs(group[0].m_evaluationScore - dna.m_evaluationScore) < threshold)
                {
                    group.Add(dna);
                    addedToSpecies = true;
                    break;
                }
            }

            // Create a new species if not similar to existing ones
            if (!addedToSpecies)
            {
                species.Add(new List<DNA<T>> { dna });
            }
        }

        return species;
    }

    private float CalculateEvaluationScoreVariance(List<DNA<T>> population)
    {
        if (population == null || population.Count == 0)
        {
            return 0f; // Return 0 or an appropriate default value
        }

        float mean = population.Average(dna => dna.m_evaluationScore);
        float variance = population.Average(dna => (dna.m_evaluationScore - mean) * (dna.m_evaluationScore - mean));
        return (float)Math.Sqrt(variance); // Standard deviation
    }

    private void TrimPopulation()
    {
        if (m_Population.Count <= m_PopulationSize)
            return;

        // remove exact duplicates before trimming
        m_Population = m_Population
            .GroupBy(dna => string.Join(",", dna.Genes.Select(g => g.ToString())))
            .Select(g => g.First())
            .ToList();

        m_Population.Sort((a, b) => b.m_evaluationScore.CompareTo(a.m_evaluationScore));

        if (m_Population.Count > m_PopulationSize)
        {
            int excess = m_Population.Count - m_PopulationSize;
            m_Population.RemoveRange(m_PopulationSize, excess);
        }
    }

    private void AdjustMutationRate()
    {
        float evaluationScoreImprovement = Math.Abs(m_BestEvaluationScore - m_LastEvaluationScore);

        if (evaluationScoreImprovement < 0.001f)
        {
            // Not improving then increase mutation rate more aggressively
            m_MutationRate = Math.Min(m_MutationRate * 1.2f, 0.2f); // upper cap raised
        }
        else
        {
            // Improving then decay mutation more gently
            m_MutationRate = Math.Max(m_MutationRate * 0.95f, 0.01f); // don't go too low
        }

        // force mutation to cool down over time
        float decayFactor = 1f - (0.8f * m_Generation / 500f);
        m_MutationRate *= Mathf.Clamp01(decayFactor);
    }


    private string lastEnabledWatchVariable = null;
    public int sequenceObjectiveIndex = 0;
    private int sequenceObjectiveCount = 0;
    private readonly HashSet<string> completedSequenceObjectives = new();


    public void EnableObjectiveItems()
    {
        var groupData = balancerConfiguration.balancerConfigObjectiveItemGroupData;

        // Single-Objective: use all objectives together
        if (ga_Balancer.isSingleObjective == 0)
        {
            //foreach (var item in groupData.SelectMany(g => g.balancerConfigObjectiveItemData))
            //{
            //    item.enabled = true;
            //}

            foreach (var item in groupData.SelectMany(g => g.balancerConfigObjectiveItemData))
            {
                item.enabled = true;
            }

            for (int i = 0; i < groupData.Count; i++)
            {

            }
            return;
        }

        // Multi-Objective: also enable all, GA handles scalar / Pareto aggregate
        if (ga_Balancer.isSingleObjective == 1)
        {
            foreach (var item in groupData.SelectMany(g => g.balancerConfigObjectiveItemData))
            {
                item.enabled = true;
            }
            return;
        }

        // Sequence-Objective: enable only ONE objective at a time
        if (ga_Balancer.isSingleObjective == 2)
        {
            // Collect distinct objective names in a stable order
            var configuredNames = groupData
                .SelectMany(g => g.balancerConfigObjectiveItemData)
                .Select(d => d.objectiveVariableName)
                .Distinct()
                .ToList();

            var distinctNames = sequenceObjectiveOrder.Count > 0
                ? sequenceObjectiveOrder
                : configuredNames;

            if (distinctNames.Count == 0)
                return;

            sequenceObjectiveCount = distinctNames.Count;

            // Clamp index
            if (sequenceObjectiveIndex < 0)
                sequenceObjectiveIndex = 0;
            if (sequenceObjectiveIndex >= sequenceObjectiveCount)
                sequenceObjectiveIndex = sequenceObjectiveCount - 1;

            string currentObjectiveName = distinctNames[sequenceObjectiveIndex];

            foreach (var group in groupData)
            {
                foreach (var item in group.balancerConfigObjectiveItemData)
                {
                    bool isCurrent = item.objectiveVariableName == currentObjectiveName;
                    bool wasCompleted = completedSequenceObjectives.Contains(item.objectiveVariableName);
                    item.enabled = isCurrent || wasCompleted;
                }
            }

            lastEnabledWatchVariable = currentObjectiveName;
            return;
        }
    }

    public bool MoveToNextSequenceObjective()
    {
        if (ga_Balancer.isSingleObjective != 2 || sequenceObjectiveCount <= 0)
            return false;

        var order = sequenceObjectiveOrder.Count > 0
            ? sequenceObjectiveOrder
            : balancerConfiguration.balancerConfigObjectiveItemGroupData
                .SelectMany(g => g.balancerConfigObjectiveItemData)
                .Select(item => item.objectiveVariableName)
                .Distinct()
                .ToList();

        if (sequenceObjectiveIndex >= 0 && sequenceObjectiveIndex < order.Count)
            completedSequenceObjectives.Add(order[sequenceObjectiveIndex]);

        if (sequenceObjectiveIndex < sequenceObjectiveCount - 1)
        {
            sequenceObjectiveIndex++;
            EnableObjectiveItems();
            return true;
        }

        return false;
    }

    public DNA<T> BeginNextSequenceObjective()
    {
        DNA<T> seed = SuccessfulDNA != null
            ? (DNA<T>)SuccessfulDNA.Clone()
            : (DNA<T>)currentDNA.Clone();

        seed.m_evaluationScore = 0f;
        seed.Objectives = new List<ObjectiveScore>();
        seed.ParetoRank = 0;
        seed.CrowdingDistance = 0f;

        currentDNA = seed;
        SuccessfulDNA = null;
        completedBalancing = false;
        m_Population.Clear();
        m_ElitePopulation.Clear();
        m_concurrentRunPopulation.Clear();
        m_BestEvaluationScore = 0f;
        m_LastEvaluationScore = 0f;
        lastAvgEvaluationScore = 0f;
        stagnationCounter = 0;
        repeatRunCounter = 0;
        return currentDNA;
    }

    public (DNA<T> parent1, DNA<T> parent2) ChooseParents(List<DNA<T>> dnas)
    {
        DNA<T> parent1 = TournamentSelection(dnas);
        DNA<T> parent2;

        // Ensure two different parents
        do
        {
            parent2 = TournamentSelection(dnas);
        } while (parent2 == parent1 && dnas.Count > 1);

        return (parent1, parent2);
    }

    private DNA<T> TournamentSelection(List<DNA<T>> population, int tournamentSize = 3)
    {
        var tournament = new List<DNA<T>>();
        for (int i = 0; i < tournamentSize; i++)
        {
            var selected = population[m_Random.Next(population.Count)];
            tournament.Add(selected);
        }

        // return tournament.OrderByDescending(d => d.m_evaluationScore).First();

        // noise/variety
        return tournament.OrderByDescending(d => d.m_evaluationScore)
                         .Take(2)
                         .OrderBy(_ => m_Random.NextDouble())
                         .First();
    }

    private List<string> sequenceObjectiveOrder = new();

    public IReadOnlyList<string> SequenceObjectiveOrder => sequenceObjectiveOrder;

    public void SetSequenceObjectiveOrder(IEnumerable<string> objectiveOrder)
    {
        sequenceObjectiveOrder = objectiveOrder?
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct()
            .ToList() ?? new List<string>();

        sequenceObjectiveIndex = 0;
        sequenceObjectiveCount = sequenceObjectiveOrder.Count;
        completedSequenceObjectives.Clear();

        EnableObjectiveItems();
    }

    private BalancerConfiguration balancerConfiguration;
    private float tolerance;
    private bool ignoreConcurrentRuns;
    private float completeXSuccessfulRuns;
    private int maxRunCount;

    void InitialseValues()
    {
        balancerConfiguration = ga_Balancer.modeManager.balancerConfiguration;
        tolerance = balancerConfiguration.EvaluationScoreTolerance;
        ignoreConcurrentRuns = balancerConfiguration.ignoreConcurrentRuns;
        completeXSuccessfulRuns = (float)balancerConfiguration.CompleteXSuccessfulRuns;
        maxRunCount = balancerConfiguration.MaxRunCount;
    }
    float lastAvgEvaluationScore = 0f;

    public void PrepareData(int expectedEvaluationCount)
    {
        bool usePareto = ga_Balancer != null && ga_Balancer.IsPareto;
        completedBalancing = false;

        if (expectedEvaluationCount <= 0)
        {
            Debug.LogError("[GA] Expected evaluation count must be greater than zero.");
            ga_Balancer.currentState = SimulationState.ReadyToFinalize;
            return;
        }

        if (m_concurrentRunPopulation.Count < expectedEvaluationCount)
            return;

        var evaluations = m_concurrentRunPopulation
            .Take(expectedEvaluationCount)
            .ToList();

        DNA<T> representativeDNA = (DNA<T>)evaluations[0].Clone();

        if (usePareto || ga_Balancer.isSingleObjective == 2)
        {
            int objectiveCount = evaluations.Min(dna => dna.Objectives?.Count ?? 0);
            if (objectiveCount <= 0)
            {
                representativeDNA.m_evaluationScore = 0f;
                representativeDNA.Objectives = new List<ObjectiveScore>();
                completedBalancing = false;
                lastAvgEvaluationScore = 0f;
            }
            else
            {
                var averaged = new List<ObjectiveScore>();
                for (int objectiveIndex = 0; objectiveIndex < objectiveCount; objectiveIndex++)
                {
                    float average = evaluations.Average(dna => dna.Objectives[objectiveIndex].Value);
                    bool isMaximized = evaluations[0].Objectives[objectiveIndex].IsMaximized;
                    averaged.Add(new ObjectiveScore(average, isMaximized));
                }

                representativeDNA.Objectives = averaged;

                // All enabled objectives must pass
                // In sequential mode this includes previously completed objectives, to prevent regression
                completedBalancing = averaged.All(ObjectiveMeetsThreshold);
                representativeDNA.m_evaluationScore = averaged.Min(NormalizedSatisfaction);
                lastAvgEvaluationScore = representativeDNA.m_evaluationScore;
            }
        }
        else
        {
            lastAvgEvaluationScore = evaluations.Average(dna => dna.m_evaluationScore);
            representativeDNA.m_evaluationScore = lastAvgEvaluationScore;

            // Every repeat must pass
            completedBalancing = evaluations.All(
                dna => dna.m_evaluationScore >= 1f - tolerance);

            // In scalarised multi-objective mode also require each available objective to pass
            if (ga_Balancer.isSingleObjective == 1 &&
                evaluations.All(dna => dna.Objectives != null && dna.Objectives.Count > 0))
            {
                int objectiveCount = evaluations.Min(dna => dna.Objectives.Count);
                var averagedObjectives = new List<ObjectiveScore>();
                for (int objectiveIndex = 0; objectiveIndex < objectiveCount; objectiveIndex++)
                {
                    averagedObjectives.Add(new ObjectiveScore(
                        evaluations.Average(dna => dna.Objectives[objectiveIndex].Value),
                        evaluations[0].Objectives[objectiveIndex].IsMaximized));
                }

                representativeDNA.Objectives = averagedObjectives;
                completedBalancing &= averagedObjectives.All(ObjectiveMeetsThreshold);
            }
        }

        InsertEvaluatedCandidate(representativeDNA, usePareto);
        ga_Balancer.CompletedSession(representativeDNA.m_evaluationScore);

        if (completedBalancing)
        {
            SuccessfulDNA = (DNA<T>)representativeDNA.Clone();
            Debug.Log("[GA] Completed: success threshold met.");
        }

        m_concurrentRunPopulation.Clear();
        repeatRunCounter = 0;
        ga_Balancer.currentState = SimulationState.ReadyToFinalize;
    }

    private bool ObjectiveMeetsThreshold(ObjectiveScore objective)
    {
        return NormalizedSatisfaction(objective) >= 1f - tolerance;
    }

    private float NormalizedSatisfaction(ObjectiveScore objective)
    {
        return objective.Value;
    }

    private void InsertEvaluatedCandidate(DNA<T> candidate, bool usePareto)
    {
        m_Population.Add((DNA<T>)candidate.Clone());

        m_Population = m_Population
            .Where(dna => dna != null)
            .GroupBy(GetGeneKey)
            .Select(group => group.OrderByDescending(dna => dna.m_evaluationScore).First())
            .ToList();

        if (m_Population.Count <= m_PopulationSize)
            return;

        if (usePareto)
        {
            var evaluated = GetEvaluatedPopulation(true);
            var fronts = BuildParetoFronts(evaluated);
            foreach (var front in fronts)
                ComputeCrowdingDistance(front);

            m_Population = fronts
                .SelectMany(front => front
                    .OrderBy(ind => ind.ParetoRank)
                    .ThenByDescending(ind => ind.CrowdingDistance))
                .Take(m_PopulationSize)
                .Select(ind => (DNA<T>)ind.Clone())
                .ToList();
        }
        else
        {
            m_Population = m_Population
                .OrderByDescending(dna => dna.m_evaluationScore)
                .Take(m_PopulationSize)
                .Select(dna => (DNA<T>)dna.Clone())
                .ToList();
        }
    }

    private string GetGeneKey(DNA<T> dna)
    {
        return string.Join("|", dna.Genes.Select(gene => gene?.ToString() ?? "<null>"));
    }


    private bool Dominates(DNA<T> a, DNA<T> b)
    {
        if (a?.Objectives == null || b?.Objectives == null ||
            a.Objectives.Count == 0 || a.Objectives.Count != b.Objectives.Count)
            return false;

        bool betterInAtLeastOne = false;

        for (int i = 0; i < a.Objectives.Count; i++)
        {
            float av = a.Objectives[i].Value;
            float bv = b.Objectives[i].Value;

            if (av < bv)
                return false;

            if (av > bv)
                betterInAtLeastOne = true;
        }

        return betterInAtLeastOne;
    }

    private List<List<DNA<T>>> BuildParetoFronts(List<DNA<T>> population)
    {
        int expectedObjectiveCount = GetEnabledObjectiveCount();
        population = population
            .Where(dna => dna?.Objectives != null &&
                          dna.Objectives.Count == expectedObjectiveCount &&
                          expectedObjectiveCount > 0)
            .ToList();

        var fronts = new List<List<DNA<T>>>();
        var dominationCounts = new Dictionary<DNA<T>, int>();
        var dominates = new Dictionary<DNA<T>, List<DNA<T>>>();
        var firstFront = new List<DNA<T>>();

        foreach (var p in population)
        {
            dominates[p] = new List<DNA<T>>();
            dominationCounts[p] = 0;

            foreach (var q in population)
            {
                if (ReferenceEquals(p, q))
                    continue;

                if (Dominates(p, q))
                {
                    dominates[p].Add(q);
                }
                else if (Dominates(q, p))
                {
                    dominationCounts[p]++;
                }
            }

            if (dominationCounts[p] == 0)
            {
                p.ParetoRank = 0;
                firstFront.Add(p);
            }
        }

        if (firstFront.Count == 0)
            return fronts;

        fronts.Add(firstFront);

        int i = 0;
        while (fronts[i].Count > 0)
        {
            var nextFront = new List<DNA<T>>();

            foreach (var p in fronts[i])
            {
                foreach (var q in dominates[p])
                {
                    dominationCounts[q]--;
                    if (dominationCounts[q] == 0)
                    {
                        q.ParetoRank = i + 1;
                        nextFront.Add(q);
                    }
                }
            }

            i++;
            if (nextFront.Count > 0)
                fronts.Add(nextFront);
            else
                break;
        }

        return fronts;
    }

    private void ComputeCrowdingDistance(List<DNA<T>> front)
    {
        int n = front.Count;
        if (n == 0) return;

        foreach (var ind in front)
            ind.CrowdingDistance = 0f;

        int m = front[0].Objectives?.Count ?? 0;
        if (m == 0) return;

        if (n <= 2)
        {
            foreach (var ind in front)
                ind.CrowdingDistance = float.PositiveInfinity;
            return;
        }

        for (int obj = 0; obj < m; obj++)
        {
            var sorted = front.OrderBy(ind => ind.Objectives[obj].Value).ToList();
            sorted[0].CrowdingDistance = float.PositiveInfinity;
            sorted[n - 1].CrowdingDistance = float.PositiveInfinity;

            float min = sorted[0].Objectives[obj].Value;
            float max = sorted[n - 1].Objectives[obj].Value;
            if (Math.Abs(max - min) < 1e-6f) continue;

            for (int i = 1; i < n - 1; i++)
            {
                float prev = sorted[i - 1].Objectives[obj].Value;
                float next = sorted[i + 1].Objectives[obj].Value;
                sorted[i].CrowdingDistance += (next - prev) / (max - min);
            }
        }
    }

    private DNA<T> TournamentSelectionPareto(List<DNA<T>> population, int tournamentSize = 3)
    {
        var tournament = new List<DNA<T>>();
        for (int i = 0; i < tournamentSize; i++)
        {
            tournament.Add(population[m_Random.Next(population.Count)]);
        }

        return tournament
            .OrderBy(ind => ind.ParetoRank)
            .ThenByDescending(ind => ind.CrowdingDistance)
            .First();
    }

    public int CompareDNA(DNA<T> a, DNA<T> b)
    {
        if (a.m_evaluationScore > b.m_evaluationScore)
        {
            return -1;
        }
        else if (a.m_evaluationScore < b.m_evaluationScore)
        {
            return 1;
        }
        else
        {
            if (a.m_repeatRunSuccessRate > b.m_repeatRunSuccessRate)
            {
                return -1;
            }
            else if (a.m_repeatRunSuccessRate < b.m_repeatRunSuccessRate)
            {
                return 1;
            }
            else
            {
                return 0;
            }
        }
    }

    public DNA<T> ChooseParent(List<DNA<T>> dnas)
    {
        bool allZeroEvaluationScore = dnas.All(individual => individual.m_evaluationScore == 0);

        if (allZeroEvaluationScore)
        {
            int randomIndex = m_Random.Next(0, dnas.Count);
            return dnas[randomIndex];
        }
        else
        {
            double randomNumber = m_Random.NextDouble() * m_EvaluationSum;

            for (int i = 0; i < dnas.Count; i++)
            {
                if (randomNumber < dnas[i].m_evaluationScore)
                {
                    return dnas[i];
                }

                randomNumber -= dnas[i].m_evaluationScore;
            }
        }

        return null;
    }

    internal void NewCandidate()
    {
        dnaPool.Clear();
        m_Population.Clear();
        m_ElitePopulation.Clear();
        m_concurrentRunPopulation.Clear();
        m_BestEvaluationScore = 0;
        m_LastEvaluationScore = 0;
        repeatRunCounter = 0;
        stagnationCounter = 0;
        SuccessfulDNA = null;
        initialDNA = null;
        completedSequenceObjectives.Clear();
        LazyInitalise();
    }

}

public class DNA<T> : ICloneable
{
    public T[] Genes { get; set; }
    public float m_evaluationScore { get; set; }
    public System.Random m_Random;
    public Func<int, bool, bool, T> m_GetRandomGene;
    public float m_repeatRunSuccessRate;
    public bool m_GenerateGenes;
    private readonly Func<int, float, bool> m_IsInvalidZero;
    public List<ObjectiveScore> Objectives { get; set; } = new List<ObjectiveScore>();
    public int ParetoRank { get; set; }
    public float CrowdingDistance { get; set; }


    public DNA(
        int size,
        System.Random random,
        Func<int, bool, bool, T> GetRandomGene,
        float repeatRunSuccessRate,
        Func<int, float, bool> isInvalidZero = null,
        bool shouldGenerateGenes = true)
    {
        Genes = new T[size];
        m_Random = random;
        m_GetRandomGene = GetRandomGene;
        m_repeatRunSuccessRate = repeatRunSuccessRate;
        m_IsInvalidZero = isInvalidZero;
        m_GenerateGenes = shouldGenerateGenes;

        if (m_GenerateGenes)
        {
            InitGenes();
        }
    }

    public void InitGenes()
    {
        for (int i = 0; i < Genes.Length; i++)
        {
            Genes[i] = m_GetRandomGene(i, false, m_GenerateGenes);
        }
    }

    public DNA<T> Crossover(DNA<T> secondParent)
    {
        DNA<T> child = new DNA<T>(
            Genes.Length,
            m_Random,
            m_GetRandomGene,
            m_repeatRunSuccessRate,
            m_IsInvalidZero,
            shouldGenerateGenes: false);

        for (int i = 0; i < Genes.Length; i++)
        {
            child.Genes[i] = m_Random.NextDouble() < 0.5 ? Genes[i] : secondParent.Genes[i];

            //if (child.Genes[i] is float f && f == 0 && (m_IsInvalidZero?.Invoke(i, f) ?? true))
            //{
            //    Debug.LogError($"[Crossover] Gene[{i}] inherited 0 from parents");
            //}
        }

        return child;
    }

    public float Mutation(float rate)
    {
        int mutatedCounter = 0;
        bool mutated = false;

        for (int i = 0; i < Genes.Length; i++)
        {
            if (m_Random.NextDouble() < rate)
            {
                Genes[i] = m_GetRandomGene(i, true, true);
                mutatedCounter++;
                mutated = true;
            }
        }

        if (!mutated && Genes.Length > 0)
        {
            int forcedIndex = m_Random.Next(Genes.Length);
            Genes[forcedIndex] = m_GetRandomGene(forcedIndex, true, true);
            mutatedCounter++;
        }

        return mutatedCounter;
    }


    public object Clone()
    {
        DNA<T> clonedDNA = new DNA<T>(
            Genes.Length,
            m_Random,
            m_GetRandomGene,
            m_repeatRunSuccessRate,
            m_IsInvalidZero,
            shouldGenerateGenes: false);

        for (int i = 0; i < Genes.Length; i++)
        {
            clonedDNA.Genes[i] = Genes[i];
        }

        if (Objectives != null)
        {
            clonedDNA.Objectives = Objectives
                .Select(o => new ObjectiveScore(o.Value, o.IsMaximized))
                .ToList();
        }

        clonedDNA.m_evaluationScore = m_evaluationScore;
        clonedDNA.m_repeatRunSuccessRate = m_repeatRunSuccessRate;
        clonedDNA.ParetoRank = ParetoRank;
        clonedDNA.CrowdingDistance = CrowdingDistance;

        return clonedDNA;
    }
}