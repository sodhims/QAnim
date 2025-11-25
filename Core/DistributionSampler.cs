using System;
using QueueAnimation.Configuration;
using QueueAnimation.Distributions;

namespace QueueAnimation.Core
{
    /// <summary>
    /// Generates random samples from various probability distributions
    /// Uses the Distributions namespace for implementation
    /// </summary>
    public static class DistributionSampler
    {
        /// <summary>
        /// Generate a sample from the specified distribution
        /// </summary>
        /// <param name="config">Distribution configuration</param>
        /// <param name="random">Random number generator</param>
        /// <returns>Sample value in milliseconds</returns>
        public static int Sample(DistributionConfig config, Random random)
        {
            var dist = DistributionRegistry.Create(config.Type, config.Param1, config.Param2, config.Param3);
            return Math.Max(1, (int)dist.Sample(random));
        }

        /// <summary>
        /// Get a human-readable description of the distribution
        /// </summary>
        public static string Describe(DistributionConfig config)
        {
            var dist = DistributionRegistry.Create(config.Type, config.Param1, config.Param2, config.Param3);
            return dist.GetDescription();
        }
    }
}
