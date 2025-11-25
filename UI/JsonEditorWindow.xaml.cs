using System;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using QueueAnimation.Core;

namespace QueueAnimation.UI
{
    public partial class JsonEditorWindow : Window
    {
        private string _currentFilePath = "";
        private bool _isDirty;
        private string _inputsFolder = "";
        private bool _isLoading;
        private bool _isInitialized;

        public JsonEditorWindow(string inputsFolder)
        {
            try
            {
                Logger.UIInfo("JsonEditorWindow constructor starting");
                InitializeComponent();
                
                _inputsFolder = Path.GetFullPath(inputsFolder);
                Logger.UIInfo($"Inputs folder: {_inputsFolder}");
                
                if (!Directory.Exists(_inputsFolder))
                {
                    Logger.UIInfo($"Creating inputs folder: {_inputsFolder}");
                    Directory.CreateDirectory(_inputsFolder);
                }
                
                _isInitialized = true;
                Loaded += OnWindowLoaded;
                Logger.UIInfo("JsonEditorWindow constructor completed");
            }
            catch (Exception ex)
            {
                Logger.UIError("JsonEditorWindow constructor failed", ex);
                throw;
            }
        }

        private void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            try
            {
                Logger.UIInfo("JsonEditorWindow loaded, loading default file");
                string defaultFile = Path.Combine(_inputsFolder, "simulation_config.json");
                LoadFile(defaultFile);
            }
            catch (Exception ex)
            {
                Logger.UIError("OnWindowLoaded failed", ex);
                StatusText.Text = $"Error: {ex.Message}";
            }
        }

        private void LoadFile(string path)
        {
            if (!_isInitialized) return;
            
            _isLoading = true;
            Logger.UIInfo($"LoadFile: {path}");
            
            try
            {
                if (File.Exists(path))
                {
                    Editor.Text = File.ReadAllText(path);
                    _currentFilePath = path;
                    _isDirty = false;
                    UpdateTitle();
                    FilePathText.Text = path;
                    StatusText.Text = "File loaded";
                    ValidationStatus.Text = "Not validated";
                    ValidationStatus.Foreground = System.Windows.Media.Brushes.Gray;
                    UpdateLineNumbers();
                    
                    // Update file selector without triggering event
                    string fileName = Path.GetFileName(path);
                    UpdateFileSelectorSilently(fileName);
                    
                    Logger.UIInfo($"File loaded successfully: {path}");
                }
                else
                {
                    Logger.UIWarn($"File not found: {path}");
                    Editor.Text = "";
                    _currentFilePath = "";
                    StatusText.Text = $"File not found: {Path.GetFileName(path)}";
                    FilePathText.Text = "No file";
                }
            }
            catch (Exception ex)
            {
                Logger.UIError($"LoadFile failed: {path}", ex);
                StatusText.Text = $"Error: {ex.Message}";
            }
            finally
            {
                _isLoading = false;
                _isDirty = false;
            }
        }

        private void UpdateFileSelectorSilently(string fileName)
        {
            try
            {
                FileSelector.SelectionChanged -= FileSelector_SelectionChanged;
                foreach (ComboBoxItem item in FileSelector.Items)
                {
                    if (item.Content?.ToString() == fileName)
                    {
                        FileSelector.SelectedItem = item;
                        break;
                    }
                }
                FileSelector.SelectionChanged += FileSelector_SelectionChanged;
            }
            catch (Exception ex)
            {
                Logger.UIError("UpdateFileSelectorSilently failed", ex);
            }
        }

        private void SaveFile(string path)
        {
            try
            {
                Logger.UIInfo($"SaveFile: {path}");
                File.WriteAllText(path, Editor.Text ?? "");
                _currentFilePath = path;
                _isDirty = false;
                UpdateTitle();
                FilePathText.Text = path;
                StatusText.Text = "File saved";
                Logger.UIInfo($"File saved: {path}");
            }
            catch (Exception ex)
            {
                Logger.UIError($"SaveFile failed: {path}", ex);
                MessageBox.Show($"Error saving file: {ex.Message}", "Error", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void UpdateTitle()
        {
            try
            {
                string fileName = string.IsNullOrEmpty(_currentFilePath) ? "Untitled" : Path.GetFileName(_currentFilePath);
                Title = $"JSON Editor - {fileName}{(_isDirty ? " *" : "")}";
            }
            catch { }
        }

        private void UpdateLineNumbers()
        {
            try
            {
                if (Editor == null || LineNumbers == null) return;
                
                string text = Editor.Text ?? "";
                int lineCount = Math.Max(1, text.Split('\n').Length);
                var lines = new System.Text.StringBuilder();
                for (int i = 1; i <= lineCount; i++)
                {
                    lines.AppendLine(i.ToString());
                }
                LineNumbers.Text = lines.ToString().TrimEnd();
            }
            catch (Exception ex)
            {
                Logger.UIError("UpdateLineNumbers failed", ex);
            }
        }

        private bool ValidateJson()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(Editor.Text))
                {
                    ValidationStatus.Text = "Empty";
                    ValidationStatus.Foreground = System.Windows.Media.Brushes.Gray;
                    return false;
                }
                
                JsonDocument.Parse(Editor.Text);
                ValidationStatus.Text = "Valid JSON";
                ValidationStatus.Foreground = System.Windows.Media.Brushes.Green;
                StatusText.Text = "JSON is valid";
                return true;
            }
            catch (JsonException ex)
            {
                ValidationStatus.Text = "Invalid JSON";
                ValidationStatus.Foreground = System.Windows.Media.Brushes.Red;
                StatusText.Text = $"Line {ex.LineNumber}: {ex.Message}";
                return false;
            }
        }

        private void FormatJson()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(Editor.Text)) return;
                
                var doc = JsonDocument.Parse(Editor.Text);
                var options = new JsonSerializerOptions { WriteIndented = true };
                Editor.Text = JsonSerializer.Serialize(doc, options);
                StatusText.Text = "JSON formatted";
                ValidationStatus.Text = "Valid JSON";
                ValidationStatus.Foreground = System.Windows.Media.Brushes.Green;
            }
            catch (JsonException ex)
            {
                MessageBox.Show($"Cannot format invalid JSON:\n{ex.Message}", "Format Error", 
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void CompactJson()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(Editor.Text)) return;
                
                var doc = JsonDocument.Parse(Editor.Text);
                var options = new JsonSerializerOptions { WriteIndented = false };
                Editor.Text = JsonSerializer.Serialize(doc, options);
                StatusText.Text = "JSON compacted";
            }
            catch (JsonException ex)
            {
                MessageBox.Show($"Cannot compact invalid JSON:\n{ex.Message}", "Compact Error", 
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void Open_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new OpenFileDialog
                {
                    Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
                    InitialDirectory = Directory.Exists(_inputsFolder) ? _inputsFolder : Environment.CurrentDirectory
                };
                
                if (dialog.ShowDialog() == true)
                {
                    LoadFile(dialog.FileName);
                }
            }
            catch (Exception ex)
            {
                Logger.UIError("Open_Click failed", ex);
            }
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (string.IsNullOrEmpty(_currentFilePath))
                {
                    SaveAs_Click(sender, e);
                }
                else
                {
                    SaveFile(_currentFilePath);
                }
            }
            catch (Exception ex)
            {
                Logger.UIError("Save_Click failed", ex);
            }
        }

        private void SaveAs_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new SaveFileDialog
                {
                    Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
                    InitialDirectory = Directory.Exists(_inputsFolder) ? _inputsFolder : Environment.CurrentDirectory
                };
                
                if (dialog.ShowDialog() == true)
                {
                    SaveFile(dialog.FileName);
                }
            }
            catch (Exception ex)
            {
                Logger.UIError("SaveAs_Click failed", ex);
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void Undo_Click(object sender, RoutedEventArgs e) { try { Editor.Undo(); } catch { } }
        private void Redo_Click(object sender, RoutedEventArgs e) { try { Editor.Redo(); } catch { } }
        private void Cut_Click(object sender, RoutedEventArgs e) { try { Editor.Cut(); } catch { } }
        private void Copy_Click(object sender, RoutedEventArgs e) { try { Editor.Copy(); } catch { } }
        private void Paste_Click(object sender, RoutedEventArgs e) { try { Editor.Paste(); } catch { } }
        private void SelectAll_Click(object sender, RoutedEventArgs e) { try { Editor.SelectAll(); } catch { } }

        private void FormatJson_Click(object sender, RoutedEventArgs e) { try { FormatJson(); } catch { } }
        private void CompactJson_Click(object sender, RoutedEventArgs e) { try { CompactJson(); } catch { } }
        private void ValidateJson_Click(object sender, RoutedEventArgs e) { try { ValidateJson(); } catch { } }

        private void FileSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                if (_isLoading || !_isInitialized) return;
                if (FileSelector.SelectedItem is not ComboBoxItem item) return;
                
                string fileName = item.Content?.ToString() ?? "";
                if (string.IsNullOrEmpty(fileName)) return;
                
                string path = Path.Combine(_inputsFolder, fileName);
                Logger.UIInfo($"FileSelector changed to: {fileName}");
                
                if (_isDirty)
                {
                    var result = MessageBox.Show("Save changes before switching files?", "Unsaved Changes",
                        MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                        
                    if (result == MessageBoxResult.Yes)
                    {
                        Save_Click(sender, e);
                    }
                    else if (result == MessageBoxResult.Cancel)
                    {
                        return;
                    }
                }
                
                LoadFile(path);
            }
            catch (Exception ex)
            {
                Logger.UIError("FileSelector_SelectionChanged failed", ex);
            }
        }

        private void Reload_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!string.IsNullOrEmpty(_currentFilePath))
                {
                    if (_isDirty)
                    {
                        var result = MessageBox.Show("Discard changes and reload?", "Confirm Reload",
                            MessageBoxButton.YesNo, MessageBoxImage.Question);
                        if (result != MessageBoxResult.Yes) return;
                    }
                    LoadFile(_currentFilePath);
                }
            }
            catch (Exception ex)
            {
                Logger.UIError("Reload_Click failed", ex);
            }
        }

        private void Editor_TextChanged(object sender, TextChangedEventArgs e)
        {
            try
            {
                if (_isLoading || !_isInitialized) return;
                
                _isDirty = true;
                UpdateTitle();
                UpdateLineNumbers();
                
                if (ValidationStatus != null)
                {
                    ValidationStatus.Text = "Not validated";
                    ValidationStatus.Foreground = System.Windows.Media.Brushes.Gray;
                }
            }
            catch { }
        }

        private void Editor_SelectionChanged(object sender, RoutedEventArgs e)
        {
            try
            {
                if (Editor == null || CursorPosition == null || !_isInitialized) return;
                
                int caretIndex = Editor.CaretIndex;
                if (caretIndex < 0) caretIndex = 0;
                
                int lineIndex = Editor.GetLineIndexFromCharacterIndex(caretIndex);
                if (lineIndex >= 0)
                {
                    int charIndex = Editor.GetCharacterIndexFromLineIndex(lineIndex);
                    int colIndex = caretIndex - charIndex;
                    CursorPosition.Text = $"Ln {lineIndex + 1}, Col {colIndex + 1}";
                }
            }
            catch
            {
                if (CursorPosition != null)
                    CursorPosition.Text = "Ln 1, Col 1";
            }
        }

        private void TemplateSimConfig_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var template = @"{
  ""System"": {
    ""InputBufferSize"": 100,
    ""MinJobGenerationDelay"": 200,
    ""MaxJobGenerationDelay"": 600,
    ""MinEntryDelay"": 300,
    ""MaxEntryDelay"": 800
  },
  ""Queues"": [
    {
      ""Id"": 0,
      ""Name"": ""Queue 1"",
      ""Capacity"": 10,
      ""MinServiceTime"": 1500,
      ""MaxServiceTime"": 3500
    }
  ],
  ""JobCategories"": [
    {
      ""Name"": ""TypeA"",
      ""Color"": ""#FF4444"",
      ""SpawnProbability"": 1.0,
      ""InitialQueueProbabilities"": {
        ""0"": 1.0
      },
      ""RoutingProbabilities"": {
        ""0"": { ""-1"": 1.0 }
      }
    }
  ]
}";
                if (_isDirty)
                {
                    var result = MessageBox.Show("Replace current content with template?", "Confirm",
                        MessageBoxButton.YesNo, MessageBoxImage.Question);
                    if (result != MessageBoxResult.Yes) return;
                }
                _isLoading = true;
                Editor.Text = template;
                _isLoading = false;
                _isDirty = true;
                _currentFilePath = "";
                UpdateTitle();
                UpdateLineNumbers();
            }
            catch (Exception ex)
            {
                Logger.UIError("TemplateSimConfig_Click failed", ex);
            }
        }

        private void TemplateViewConfig_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var template = @"{
  ""AnimationSpeed"": 1.0,
  ""CircleRadius"": 8,
  ""Spacing"": 20,
  ""CategoryColors"": {
    ""TypeA"": ""#FF4444""
  }
}";
                if (_isDirty)
                {
                    var result = MessageBox.Show("Replace current content with template?", "Confirm",
                        MessageBoxButton.YesNo, MessageBoxImage.Question);
                    if (result != MessageBoxResult.Yes) return;
                }
                _isLoading = true;
                Editor.Text = template;
                _isLoading = false;
                _isDirty = true;
                _currentFilePath = "";
                UpdateTitle();
                UpdateLineNumbers();
            }
            catch (Exception ex)
            {
                Logger.UIError("TemplateViewConfig_Click failed", ex);
            }
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            try
            {
                if (_isDirty)
                {
                    var result = MessageBox.Show("Save changes before closing?", "Unsaved Changes",
                        MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                        
                    if (result == MessageBoxResult.Yes)
                    {
                        Save_Click(this, new RoutedEventArgs());
                    }
                    else if (result == MessageBoxResult.Cancel)
                    {
                        e.Cancel = true;
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.UIError("OnClosing failed", ex);
            }
            base.OnClosing(e);
        }
    }
}
