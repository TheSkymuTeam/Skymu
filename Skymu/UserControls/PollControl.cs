using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using System;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using Yggdrasil.Models;

namespace Skymu.Controls
{
    public sealed class PollControl : UserControl
    {
        public static readonly StyledProperty<Poll> PollProperty =
            AvaloniaProperty.Register<PollControl, Poll>(nameof(Poll));

        private readonly StackPanel _root;
        private Poll _subscribedPoll;

        public Poll Poll
        {
            get => GetValue(PollProperty);
            set => SetValue(PollProperty, value);
        }

        public PollControl()
        {
            _root = new StackPanel { Spacing = 6 };
            Content = _root;
            IsVisible = false;
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property == PollProperty)
            {
                HookPoll(change.GetNewValue<Poll>());
                Rebuild();
            }
        }

        private void HookPoll(Poll poll)
        {
            if (_subscribedPoll != null)
            {
                _subscribedPoll.PropertyChanged -= Poll_PropertyChanged;
                if (_subscribedPoll.Answers != null)
                {
                    _subscribedPoll.Answers.CollectionChanged -= Answers_CollectionChanged;
                    foreach (var a in _subscribedPoll.Answers)
                        a.PropertyChanged -= Answer_PropertyChanged;
                }
            }
            _subscribedPoll = poll;
            if (_subscribedPoll != null)
            {
                _subscribedPoll.PropertyChanged += Poll_PropertyChanged;
                if (_subscribedPoll.Answers != null)
                {
                    _subscribedPoll.Answers.CollectionChanged += Answers_CollectionChanged;
                    foreach (var a in _subscribedPoll.Answers)
                        a.PropertyChanged += Answer_PropertyChanged;
                }
            }
        }

        private void Answers_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null)
            {
                foreach (PollAnswer a in e.OldItems)
                    a.PropertyChanged -= Answer_PropertyChanged;
            }
            if (e.NewItems != null)
            {
                foreach (PollAnswer a in e.NewItems)
                    a.PropertyChanged += Answer_PropertyChanged;
            }
            Dispatcher.UIThread.Post(Rebuild);
        }

        private void Poll_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            Dispatcher.UIThread.Post(Rebuild);
        }

        private void Answer_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            Dispatcher.UIThread.Post(Rebuild);
        }

        private void Rebuild()
        {
            _root.Children.Clear();
            Poll poll = Poll;
            if (poll == null)
            {
                IsVisible = false;
                return;
            }
            IsVisible = true;

            _root.Children.Add(new TextBlock
            {
                Text = poll.Question ?? string.Empty,
                FontWeight = FontWeight.Bold,
                Foreground = ResourceBrush("Text.VeryHighContrast", Brushes.Black),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 4)
            });

            int total = poll.Answers?.Sum(a => a.Votes) ?? 0;
            bool hasMyVote = poll.Answers != null && poll.Answers.Any(a => a.MeVoted);

            if (poll.Answers != null)
            {
                foreach (var answer in poll.Answers)
                {
                    _root.Children.Add(BuildAnswerRow(poll, answer, total, hasMyVote));
                }
            }
        }

        private Control BuildAnswerRow(Poll poll, PollAnswer answer, int total, bool hasMyVote)
        {
            var row = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 6) };

            row.Children.Add(new TextBlock
            {
                Text = answer.Text ?? string.Empty,
                Foreground = ResourceBrush("Text.VeryHighContrast", Brushes.Black),
                TextWrapping = TextWrapping.Wrap
            });

            var bottom = new Grid();
            bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var button = new Button
            {
                Content = answer.VoteLabel,
                MinWidth = 90,
                Padding = new Thickness(8, 4),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };

            bool disable = poll.IsClosed || (hasMyVote && !answer.MeVoted && !poll.AllowMultiselect);
            button.IsEnabled = !poll.IsClosed && !(hasMyVote && !answer.MeVoted && !poll.AllowMultiselect);
            if (answer.MeVoted)
            {
                button.Background = ResourceBrush("Accent", Brushes.SteelBlue);
                button.Foreground = Brushes.White;
                button.BorderBrush = ResourceBrush("Accent", Brushes.SteelBlue);
            }
            else if (disable)
            {
                button.Background = ResourceBrush("Card.Background", Brushes.Transparent);
                button.Foreground = ResourceBrush("Text.LowContrast", Brushes.Gray);
                button.BorderBrush = ResourceBrush("Text.LowContrast", Brushes.Gray);
            }
            else
            {
                button.Background = ResourceBrush("Card.Background", Brushes.Transparent);
                button.Foreground = ResourceBrush("Text.VeryHighContrast", Brushes.Black);
                button.BorderBrush = ResourceBrush("Text.LowContrast", Brushes.Gray);
            }
            button.BorderThickness = new Thickness(1);
            button.CornerRadius = new CornerRadius(3);

            button.Click += async (_, _) =>
            {
                Message message = FindMessage();
                if (message == null || Universal.ActiveViewModel == null)
                    return;
                await Universal.ActiveViewModel.TogglePollVote(message, answer);
            };

            Grid.SetColumn(button, 0);
            bottom.Children.Add(button);

            double pct = total > 0 ? (answer.Votes * 100.0 / total) : 0;
            var progress = new ProgressBar
            {
                Minimum = 0,
                Maximum = 100,
                Value = pct,
                Height = 10,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            Grid.SetColumn(progress, 1);
            bottom.Children.Add(progress);

            row.Children.Add(bottom);
            return row;
        }

        private Message FindMessage()
        {
            Control current = this.Parent as Control;
            while (current != null)
            {
                if (current.DataContext is Message m)
                    return m;
                current = current.Parent as Control;
            }
            return DataContext as Message;
        }

        private static IBrush ResourceBrush(string key, IBrush fallback)
        {
            return Application.Current?.FindResource(key) as IBrush ?? fallback;
        }
    }
}
