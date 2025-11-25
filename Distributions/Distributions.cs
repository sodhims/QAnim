using System;

namespace QueueAnimation.Distributions
{
    /// <summary>
    /// Constant (deterministic) - always returns the same value
    /// </summary>
    public class ConstantDistribution : IDistribution
    {
        public string Name => "Constant";
        public double Value { get; }
        public double Mean => Value;
        public double Variance => 0;

        public ConstantDistribution(double value)
        {
            Value = Math.Max(1, value);
        }

        public double Sample(Random random) => Value;
        public string GetDescription() => $"Constant({Value:F0} ms)";
    }

    /// <summary>
    /// Uniform distribution - equal probability between min and max
    /// </summary>
    public class UniformDistribution : IDistribution
    {
        public string Name => "Uniform";
        public double Min { get; }
        public double Max { get; }
        public double Mean => (Min + Max) / 2;
        public double Variance => Math.Pow(Max - Min, 2) / 12;

        public UniformDistribution(double min, double max)
        {
            Min = Math.Max(1, Math.Min(min, max));
            Max = Math.Max(Min, max);
        }

        public double Sample(Random random) => Min + random.NextDouble() * (Max - Min);
        public string GetDescription() => $"U({Min:F0}, {Max:F0}) ms";
    }

    /// <summary>
    /// Normal (Gaussian) distribution - bell curve
    /// </summary>
    public class NormalDistribution : IDistribution
    {
        public string Name => "Normal";
        public double Mu { get; }
        public double Sigma { get; }
        public double Mean => Mu;
        public double Variance => Sigma * Sigma;

        public NormalDistribution(double mean, double stdDev)
        {
            Mu = mean;
            Sigma = Math.Max(0.001, stdDev);
        }

        public double Sample(Random random)
        {
            // Box-Muller transform
            double u1 = 1.0 - random.NextDouble();
            double u2 = random.NextDouble();
            double z = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
            return Math.Max(1, Mu + z * Sigma);
        }

        public string GetDescription() => $"N(μ={Mu:F0}, σ={Sigma:F0}) ms";
    }

    /// <summary>
    /// Exponential distribution - memoryless, used for inter-arrival times
    /// </summary>
    public class ExponentialDistribution : IDistribution
    {
        public string Name => "Exponential";
        public double Lambda { get; }
        public double Mean => 1.0 / Lambda;
        public double Variance => 1.0 / (Lambda * Lambda);

        public ExponentialDistribution(double mean)
        {
            Lambda = 1.0 / Math.Max(1, mean);
        }

        public double Sample(Random random)
        {
            return Math.Max(1, -Math.Log(1.0 - random.NextDouble()) / Lambda);
        }

        public string GetDescription() => $"Exp(mean={1.0/Lambda:F0}) ms";
    }

    /// <summary>
    /// Erlang distribution - sum of k exponential distributions
    /// Good for modeling multi-stage processes
    /// </summary>
    public class ErlangDistribution : IDistribution
    {
        public string Name => "Erlang";
        public int K { get; }
        public double Theta { get; }
        public double Mean => K * Theta;
        public double Variance => K * Theta * Theta;

        public ErlangDistribution(int shape, double scale)
        {
            K = Math.Max(1, shape);
            Theta = Math.Max(1, scale);
        }

        public double Sample(Random random)
        {
            double sum = 0;
            for (int i = 0; i < K; i++)
            {
                sum -= Theta * Math.Log(1.0 - random.NextDouble());
            }
            return Math.Max(1, sum);
        }

        public string GetDescription() => $"Erlang(k={K}, θ={Theta:F0}) ms";
    }

    /// <summary>
    /// Gamma distribution - generalization of Erlang with non-integer shape
    /// </summary>
    public class GammaDistribution : IDistribution
    {
        public string Name => "Gamma";
        public double Alpha { get; }
        public double Beta { get; }
        public double Mean => Alpha * Beta;
        public double Variance => Alpha * Beta * Beta;

        public GammaDistribution(double shape, double scale)
        {
            Alpha = Math.Max(0.001, shape);
            Beta = Math.Max(1, scale);
        }

        public double Sample(Random random)
        {
            // Marsaglia and Tsang's method
            if (Alpha >= 1)
            {
                double d = Alpha - 1.0 / 3.0;
                double c = 1.0 / Math.Sqrt(9.0 * d);
                
                while (true)
                {
                    double x, v;
                    do
                    {
                        x = SampleStandardNormal(random);
                        v = 1.0 + c * x;
                    } while (v <= 0);

                    v = v * v * v;
                    double u = random.NextDouble();
                    
                    if (u < 1.0 - 0.0331 * (x * x) * (x * x))
                        return Math.Max(1, d * v * Beta);
                    
                    if (Math.Log(u) < 0.5 * x * x + d * (1.0 - v + Math.Log(v)))
                        return Math.Max(1, d * v * Beta);
                }
            }
            else
            {
                // For alpha < 1, use alpha + 1 and adjust
                var g = new GammaDistribution(Alpha + 1, Beta);
                return Math.Max(1, g.Sample(random) * Math.Pow(random.NextDouble(), 1.0 / Alpha));
            }
        }

        private double SampleStandardNormal(Random random)
        {
            double u1 = 1.0 - random.NextDouble();
            double u2 = random.NextDouble();
            return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
        }

        public string GetDescription() => $"Gamma(α={Alpha:F2}, β={Beta:F0}) ms";
    }

    /// <summary>
    /// Weibull distribution - used for reliability/failure modeling
    /// </summary>
    public class WeibullDistribution : IDistribution
    {
        public string Name => "Weibull";
        public double K { get; }
        public double Lambda { get; }
        public double Mean => Lambda * GammaFunction(1 + 1.0 / K);
        public double Variance => Lambda * Lambda * (GammaFunction(1 + 2.0 / K) - Math.Pow(GammaFunction(1 + 1.0 / K), 2));

        public WeibullDistribution(double shape, double scale)
        {
            K = Math.Max(0.001, shape);
            Lambda = Math.Max(1, scale);
        }

        public double Sample(Random random)
        {
            double u = random.NextDouble();
            return Math.Max(1, Lambda * Math.Pow(-Math.Log(1 - u), 1.0 / K));
        }

        private double GammaFunction(double x)
        {
            // Stirling approximation for gamma function
            if (x < 0.5)
                return Math.PI / (Math.Sin(Math.PI * x) * GammaFunction(1 - x));
            
            x -= 1;
            double[] g = { 0.99999999999980993, 676.5203681218851, -1259.1392167224028,
                           771.32342877765313, -176.61502916214059, 12.507343278686905,
                           -0.13857109526572012, 9.9843695780195716e-6, 1.5056327351493116e-7 };
            
            double t = g[0];
            for (int i = 1; i < 9; i++)
                t += g[i] / (x + i);
            
            double y = x + 7.5;
            return Math.Sqrt(2 * Math.PI) * Math.Pow(y, x + 0.5) * Math.Exp(-y) * t;
        }

        public string GetDescription() => $"Weibull(k={K:F2}, λ={Lambda:F0}) ms";
    }

    /// <summary>
    /// Log-Normal distribution - log of the variable is normally distributed
    /// </summary>
    public class LogNormalDistribution : IDistribution
    {
        public string Name => "LogNormal";
        public double Mu { get; }
        public double Sigma { get; }
        public double Mean => Math.Exp(Mu + Sigma * Sigma / 2);
        public double Variance => (Math.Exp(Sigma * Sigma) - 1) * Math.Exp(2 * Mu + Sigma * Sigma);

        public LogNormalDistribution(double mu, double sigma)
        {
            Mu = mu;
            Sigma = Math.Max(0.001, sigma);
        }

        public double Sample(Random random)
        {
            double u1 = 1.0 - random.NextDouble();
            double u2 = random.NextDouble();
            double z = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
            return Math.Max(1, Math.Exp(Mu + z * Sigma));
        }

        public string GetDescription() => $"LogN(μ={Mu:F2}, σ={Sigma:F2})";
    }

    /// <summary>
    /// Triangular distribution - simple with min, max, and mode
    /// </summary>
    public class TriangularDistribution : IDistribution
    {
        public string Name => "Triangular";
        public double Min { get; }
        public double Max { get; }
        public double Mode { get; }
        public double Mean => (Min + Max + Mode) / 3;
        public double Variance => (Min * Min + Max * Max + Mode * Mode - Min * Max - Min * Mode - Max * Mode) / 18;

        public TriangularDistribution(double min, double max, double mode)
        {
            Min = Math.Max(1, Math.Min(min, Math.Min(max, mode)));
            Max = Math.Max(Min, Math.Max(min, Math.Max(max, mode)));
            Mode = Math.Max(Min, Math.Min(Max, mode == 0 ? (min + max) / 2 : mode));
        }

        public double Sample(Random random)
        {
            double u = random.NextDouble();
            double f = (Mode - Min) / (Max - Min);
            
            if (u < f)
                return Math.Max(1, Min + Math.Sqrt(u * (Max - Min) * (Mode - Min)));
            else
                return Math.Max(1, Max - Math.Sqrt((1 - u) * (Max - Min) * (Max - Mode)));
        }

        public string GetDescription() => $"Tri({Min:F0}, {Mode:F0}, {Max:F0}) ms";
    }

    /// <summary>
    /// Beta distribution - bounded between 0 and 1, scaled
    /// Good for modeling proportions or bounded durations
    /// </summary>
    public class BetaDistribution : IDistribution
    {
        public string Name => "Beta";
        public double Alpha { get; }
        public double Beta { get; }
        public double Scale { get; }
        public double Mean => Alpha / (Alpha + Beta) * Scale;
        public double Variance => (Alpha * Beta) / ((Alpha + Beta) * (Alpha + Beta) * (Alpha + Beta + 1)) * Scale * Scale;

        public BetaDistribution(double alpha, double beta, double scale = 10000)
        {
            Alpha = Math.Max(0.001, alpha);
            Beta = Math.Max(0.001, beta);
            Scale = Math.Max(1, scale);
        }

        public double Sample(Random random)
        {
            // Use gamma distributions to sample beta
            var g1 = new GammaDistribution(Alpha, 1);
            var g2 = new GammaDistribution(Beta, 1);
            
            double x = g1.Sample(random);
            double y = g2.Sample(random);
            
            return Math.Max(1, (x / (x + y)) * Scale);
        }

        public string GetDescription() => $"Beta(α={Alpha:F2}, β={Beta:F2})";
    }
}
