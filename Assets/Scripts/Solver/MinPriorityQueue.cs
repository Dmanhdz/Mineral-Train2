using System;
using System.Collections.Generic;

/// <summary>
/// Lightweight array-backed binary min-heap inspired by BlueRaja/High-Speed-Priority-Queue-for-C-Sharp.
/// Used by A* in PureGameplaySolver with zero LINQ and minimal per-node overhead.
/// </summary>
public sealed class MinPriorityQueue<TElement, TPriority> where TPriority : IComparable<TPriority>
{
    private struct HeapNode
    {
        public TElement element;
        public TPriority priority;
    }

    private HeapNode[] heap;
    private int count;

    public int Count => count;

    public MinPriorityQueue(int initialCapacity = 64)
    {
        heap = new HeapNode[Math.Max(4, initialCapacity)];
        count = 0;
    }

    public void Clear()
    {
        Array.Clear(heap, 0, count);
        count = 0;
    }

    public void Enqueue(TElement element, TPriority priority)
    {
        if (count == heap.Length)
            Array.Resize(ref heap, heap.Length * 2);

        int idx = count++;
        heap[idx] = new HeapNode { element = element, priority = priority };
        SiftUp(idx);
    }

    public TElement Dequeue()
    {
        if (!TryDequeue(out TElement element, out _))
            throw new InvalidOperationException("Priority queue is empty.");
        return element;
    }

    public bool TryDequeue(out TElement element, out TPriority priority)
    {
        if (count == 0)
        {
            element = default;
            priority = default;
            return false;
        }

        element = heap[0].element;
        priority = heap[0].priority;

        count--;
        if (count > 0)
        {
            heap[0] = heap[count];
            heap[count] = default;
            SiftDown(0);
        }
        else
        {
            heap[0] = default;
        }

        return true;
    }

    private void SiftUp(int idx)
    {
        HeapNode item = heap[idx];
        while (idx > 0)
        {
            int parent = (idx - 1) >> 1;
            if (item.priority.CompareTo(heap[parent].priority) >= 0)
                break;
            heap[idx] = heap[parent];
            idx = parent;
        }
        heap[idx] = item;
    }

    private void SiftDown(int idx)
    {
        HeapNode item = heap[idx];
        int half = count >> 1;
        while (idx < half)
        {
            int left = (idx << 1) + 1;
            int right = left + 1;
            int smallest = left;
            if (right < count && heap[right].priority.CompareTo(heap[left].priority) < 0)
                smallest = right;
            if (item.priority.CompareTo(heap[smallest].priority) <= 0)
                break;
            heap[idx] = heap[smallest];
            idx = smallest;
        }
        heap[idx] = item;
    }
}

