using System;

namespace GameLogic.Services
{
    public sealed class RandomGeneration
    {
        private readonly Random _random;

        public RandomGeneration(Random random) => _random = random;

        public bool IsRandomEventSuccessful(int chance) => _random.Next(100) < chance;
    }
}