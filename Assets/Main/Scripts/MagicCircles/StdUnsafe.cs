using System;
using Unity.Collections.LowLevel.Unsafe;

namespace std
{
    public static class Unsafe
    {
        public static unsafe T* Malloc<T>(int elementsCount = 1) where T : unmanaged
        {
            var ptr = (T*)UnsafeUtility.Malloc(UnsafeUtility.SizeOf<T>() * elementsCount, UnsafeUtility.AlignOf<T>(), Unity.Collections.Allocator.Persistent);

            if (ptr == null)
                throw new OutOfMemoryException();

            return ptr;
        }

        public static unsafe T* MallocData<T>(T data) where T : unmanaged
        {
            var ptr = Malloc<T>();
            *ptr = data;

            return ptr;
        }

        public static unsafe void Free(void* ptr)
        {
            UnsafeUtility.Free(ptr, Unity.Collections.Allocator.Persistent);
        }
    }
}
