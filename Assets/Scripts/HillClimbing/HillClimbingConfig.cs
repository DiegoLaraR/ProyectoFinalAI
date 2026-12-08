
using System;
using UnityEngine;

namespace RogueForge
{
    [Serializable]
    public class HillClimbingConfig
    {
        [Min(1)]
        public int maxIterations = 200;

        [Min(1)]
        public int maxNeighborsPerIteration = 6;

        [Min(0)]
        public float improvementThreshold = 0.0001f;

        [Min(1)]
        public int stagnationLimit = 15;

        [Min(0)]
        public int maxRestarts = 3;

        public int randomSeed = 5678;

        public bool TryValidate(out string error)
        {
            if (maxIterations < 1)
            {
                error = "Debe existir al menos una iteracion";
                return false;
            }

            if (maxNeighborsPerIteration < 1)
            {
                error = "Debe generarse al menos un vecino";
                return false;
            }

            if (stagnationLimit < 1)
            {
                error = "El limite de estancamiento debe ser positivo";
                return false;
            }

            if (maxRestarts < 0)
            {
                error = "La cantidad de reinicios no puede ser negativa";
                return false;
            }

            if (improvementThreshold < 0)
            {
                error = "El umbral de mejora no puede ser negativo";
                return false;
            }

            error = string.Empty;
            return true;
        }
    }
}
