using System;

namespace QueueAnimation.Distributions
{
    /// <summary>
    /// Interface for continuous probability distributions
    /// </summary>
    public interface IDistribution
    {
        /// <summary>
        /// Distribution name for display
        /// </summary>
        string Name { get; }
        
        /// <summary>
        /// Generate a random sample from this distribution
        /// </summary>
        double Sample(Random random);
        
        /// <summary>
        /// Get human-readable description with parameters
        /// </summary>
        string GetDescription();
        
        /// <summary>
        /// Theoretical mean of the distribution
        /// </summary>
        double Mean { get; }
        
        /// <summary>
        /// Theoretical variance of the distribution
        /// </summary>
        double Variance { get; }
    }

    /// <summary>
    /// Registry of available distribution types
    /// </summary>
    public static class DistributionRegistry
    {
        public static readonly string[] AvailableTypes = new[]
        {
            "Constant",
            "Uniform",
            "Normal",
            "Exponential",
            "Erlang",
            "Gamma",
            "Weibull",
            "LogNormal",
            "Triangular",
            "Beta"
        };

        /// <summary>
        /// Create a distribution from configuration
        /// </summary>
        public static IDistribution Create(string type, double param1, double param2, double param3 = 0)
        {
            return type.ToLower() switch
            {
                "constant" => new ConstantDistribution(param1),
                "uniform" => new UniformDistribution(param1, param2),
                "normal" => new NormalDistribution(param1, param2),
                "exponential" => new ExponentialDistribution(param1),
                "erlang" => new ErlangDistribution((int)param1, param2),
                "gamma" => new GammaDistribution(param1, param2),
                "weibull" => new WeibullDistribution(param1, param2),
                "lognormal" => new LogNormalDistribution(param1, param2),
                "triangular" => new TriangularDistribution(param1, param2, param3),
                "beta" => new BetaDistribution(param1, param2),
                _ => new UniformDistribution(param1, param2)
            };
        }

        /// <summary>
        /// Get parameter descriptions for a distribution type
        /// </summary>
        public static (string Param1, string Param2, string Param3, bool UseParam3) GetParameterNames(string type)
        {
            return type.ToLower() switch
            {
                "constant" => ("Value (ms)", "", "", false),
                "uniform" => ("Min (ms)", "Max (ms)", "", false),
                "normal" => ("Mean (ms)", "StdDev (ms)", "", false),
                "exponential" => ("Mean (ms)", "", "", false),
                "erlang" => ("Shape (k)", "Scale (θ ms)", "", false),
                "gamma" => ("Shape (α)", "Scale (β ms)", "", false),
                "weibull" => ("Shape (k)", "Scale (λ ms)", "", false),
                "lognormal" => ("μ (log)", "σ (log)", "", false),
                "triangular" => ("Min (ms)", "Max (ms)", "Mode (ms)", true),
                "beta" => ("Alpha (α)", "Beta (β)", "", false),
                _ => ("Param1", "Param2", "", false)
            };
        }
    }
}
