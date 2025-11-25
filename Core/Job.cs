using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace QueueAnimation.Core
{
    public class Job
    {
        public int Id { get; set; }
        public string Category { get; set; } = "";
        public Color PrimaryColor { get; set; }
        public Color? SecondaryColor { get; set; }
        public Grid Container { get; set; } = null!;
        public int TimesServiced { get; set; }
        public int LastQueueId { get; set; } = -1;
        
        // Timing data for wait time tracking
        public DateTime QueueArrivalTime { get; set; }
        public DateTime ServiceStartTime { get; set; }
        
        private double _radius;

        public void CreateVisual(double radius, Color color)
        {
            _radius = radius;
            PrimaryColor = color;
            
            Container = new Grid
            {
                Width = radius * 2,
                Height = radius * 2
            };

            var circle = new Ellipse
            {
                Width = radius * 2,
                Height = radius * 2,
                Fill = new SolidColorBrush(color),
                Stroke = Brushes.White,
                StrokeThickness = 1.5
            };
            Container.Children.Add(circle);
        }

        public void UpdateColor(Color newColor)
        {
            PrimaryColor = newColor;
            if (Container.Children.Count > 0 && Container.Children[0] is Ellipse ellipse)
            {
                ellipse.Fill = new SolidColorBrush(newColor);
            }
        }

        public void MakeTwoTone(Color secondColor)
        {
            if (SecondaryColor.HasValue) return;
            
            SecondaryColor = secondColor;
            Container.Children.Clear();

            var leftClip = new RectangleGeometry(new Rect(0, 0, _radius, _radius * 2));
            var leftHalf = new Ellipse
            {
                Width = _radius * 2,
                Height = _radius * 2,
                Fill = new SolidColorBrush(PrimaryColor),
                Clip = leftClip
            };

            var rightClip = new RectangleGeometry(new Rect(_radius, 0, _radius, _radius * 2));
            var rightHalf = new Ellipse
            {
                Width = _radius * 2,
                Height = _radius * 2,
                Fill = new SolidColorBrush(secondColor),
                Clip = rightClip
            };

            var border = new Ellipse
            {
                Width = _radius * 2,
                Height = _radius * 2,
                Stroke = Brushes.White,
                StrokeThickness = 1.5,
                Fill = Brushes.Transparent
            };

            Container.Children.Add(leftHalf);
            Container.Children.Add(rightHalf);
            Container.Children.Add(border);
        }
    }
}
