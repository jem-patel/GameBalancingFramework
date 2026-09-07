using System;
using UnityEngine;
using Unity.MLAgentsExamples;

public class PyramidArea : Area
{
    public GameObject pyramid;
    public GameObject stonePyramid;
    public GameObject[] spawnAreas;
    public int numPyra;
    public float range;

    System.Random m_ResetRandom;

    public void BeginDeterministicReset(int seed)
    {
        m_ResetRandom = new System.Random(seed);
    }

    public void EndDeterministicReset()
    {
        m_ResetRandom = null;
    }

    public int[] GetSpawnOrder(int count)
    {
        var items = new int[count];
        for (var i = 0; i < count; i++)
        {
            items[i] = i;
        }

        for (var i = count - 1; i > 0; i--)
        {
            var swapIndex = m_ResetRandom != null
                ? m_ResetRandom.Next(0, i + 1)
                : UnityEngine.Random.Range(0, i + 1);

            var temp = items[i];
            items[i] = items[swapIndex];
            items[swapIndex] = temp;
        }

        return items;
    }

    public float GetRandomYRotation()
    {
        return m_ResetRandom != null
            ? (float)(m_ResetRandom.NextDouble() * 360.0)
            : UnityEngine.Random.Range(0f, 360f);
    }

    public void CreatePyramid(int numObjects, int spawnAreaIndex)
    {
        CreateObject(numObjects, pyramid, spawnAreaIndex);
    }

    public void CreateStonePyramid(int numObjects, int spawnAreaIndex)
    {
        CreateObject(numObjects, stonePyramid, spawnAreaIndex);
    }

    void CreateObject(int numObjects, GameObject desiredObject, int spawnAreaIndex)
    {
        for (var i = 0; i < numObjects; i++)
        {
            var newObject = Instantiate(desiredObject, Vector3.zero,
                Quaternion.Euler(0f, 0f, 0f), transform);
            PlaceObject(newObject, spawnAreaIndex);
        }
    }

    public void PlaceObject(GameObject objectToPlace, int spawnAreaIndex)
    {
        var spawnTransform = spawnAreas[spawnAreaIndex].transform;
        var xRange = spawnTransform.localScale.x / 2.1f;
        var zRange = spawnTransform.localScale.z / 2.1f;

        var xOffset = m_ResetRandom != null
            ? Mathf.Lerp(-xRange, xRange, (float)m_ResetRandom.NextDouble())
            : UnityEngine.Random.Range(-xRange, xRange);

        var zOffset = m_ResetRandom != null
            ? Mathf.Lerp(-zRange, zRange, (float)m_ResetRandom.NextDouble())
            : UnityEngine.Random.Range(-zRange, zRange);

        objectToPlace.transform.position = new Vector3(xOffset, 2f, zOffset)
            + spawnTransform.position;
    }

    public void CleanPyramidArea()
    {
        foreach (Transform child in transform)
            if (child.CompareTag("pyramid"))
            {
                Destroy(child.gameObject);
            }
    }

    public override void ResetArea()
    {
    }
}
