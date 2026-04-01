using System.Collections;
using UnityEngine;

namespace MimesisClone.Services
{
    public interface ICoroutineRunner
    {
        Coroutine Run(IEnumerator routine);
    }
}
