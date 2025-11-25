using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using QueueAnimation.Core;

namespace QueueAnimation.Animation
{
    public class JobBuffer
    {
        protected readonly List<Job> _jobs = new();
        protected readonly Canvas _canvas;
        
        public string Name { get; }
        public double X { get; }
        public double Y { get; }
        public double Spacing { get; set; }
        public double Width { get; }
        public double Height { get; }
        public Color BorderColor { get; }
        public Color BackgroundColor { get; }
        public int MaxCapacity { get; set; } = int.MaxValue;
        public int ItemsPerRow { get; set; } = 100;
        public double RowSpacing { get; set; } = 0;
        
        public int Count => _jobs.Count;
        public IReadOnlyList<Job> Jobs => _jobs;
        public bool IsFull => _jobs.Count >= MaxCapacity;
        
        public double SpeedMultiplier { get; set; } = 1.0;

        public JobBuffer(Canvas canvas, string name, double x, double y, 
            double width, double height, double spacing,
            Color borderColor, Color backgroundColor)
        {
            _canvas = canvas;
            Name = name;
            X = x;
            Y = y;
            Width = width;
            Height = height;
            Spacing = spacing;
            BorderColor = borderColor;
            BackgroundColor = backgroundColor;
        }

        public virtual void Draw(double labelX, double labelY)
        {
            var label = new TextBlock
            {
                Text = $"{Name}:",
                FontSize = 13,
                FontWeight = FontWeights.Bold
            };
            Canvas.SetLeft(label, labelX);
            Canvas.SetTop(label, labelY);
            _canvas.Children.Add(label);

            var border = new Border
            {
                Width = Width,
                Height = Height,
                BorderBrush = new SolidColorBrush(BorderColor),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(3),
                Background = new SolidColorBrush(BackgroundColor)
            };
            Canvas.SetLeft(border, X - 5);
            Canvas.SetTop(border, Y - 5);
            _canvas.Children.Add(border);
        }

        protected (double x, double y) GetPositionForIndex(int index)
        {
            int row = index / ItemsPerRow;
            int col = index % ItemsPerRow;
            double x = X + (col * Spacing);
            double y = Y + (row * (Spacing + RowSpacing));
            return (x, y);
        }

        public void AddJob(Job job)
        {
            _jobs.Add(job);
            var pos = GetPositionForIndex(_jobs.Count - 1);
            Canvas.SetLeft(job.Container, pos.x);
            Canvas.SetTop(job.Container, pos.y);
        }

        public void AddJobWithAnimation(Job job, Action? onComplete = null)
        {
            int targetIndex = _jobs.Count;
            _jobs.Add(job);
            AnimateJobTo(job, targetIndex, onComplete);
        }

        public Job? RemoveFirst()
        {
            if (_jobs.Count == 0) return null;
            var job = _jobs[0];
            _jobs.RemoveAt(0);
            return job;
        }

        public void Clear()
        {
            _jobs.Clear();
        }

        public void AnimateJobTo(Job job, int targetIndex, Action? onComplete = null)
        {
            var pos = GetPositionForIndex(targetIndex);
            double duration = 0.3 * SpeedMultiplier;

            var animX = new DoubleAnimation
            {
                To = pos.x,
                Duration = TimeSpan.FromSeconds(Math.Max(0.03, duration)),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };

            var animY = new DoubleAnimation
            {
                To = pos.y,
                Duration = TimeSpan.FromSeconds(Math.Max(0.03, duration)),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };

            if (onComplete != null)
            {
                animX.Completed += (s, e) => onComplete();
            }

            job.Container.BeginAnimation(Canvas.LeftProperty, animX);
            job.Container.BeginAnimation(Canvas.TopProperty, animY);
        }

        public void Reposition()
        {
            for (int i = 0; i < _jobs.Count; i++)
            {
                AnimateJobTo(_jobs[i], i);
            }
        }
    }
}
