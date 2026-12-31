using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.Win32;
using ClipboardManager.Helpers;
using ClipboardManager.Models;
using ClipboardManager.Services;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxImage = System.Windows.MessageBoxImage;
using RadioButton = System.Windows.Controls.RadioButton;
using TextBox = System.Windows.Controls.TextBox;
using Rectangle = System.Windows.Shapes.Rectangle;
using ShapePath = System.Windows.Shapes.Path;
using Brushes = System.Windows.Media.Brushes;
using Cursors = System.Windows.Input.Cursors;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using VerticalAlignment = System.Windows.VerticalAlignment;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Point = System.Windows.Point;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using Clipboard = System.Windows.Clipboard;

namespace ClipboardManager.Views;

public partial class ImageAnnotatorWindow : Window
{
    private enum ActiveTool
    {
        Pen,
        Highlighter,
        Rectangle,
        Ellipse,
        Arrow,
        Line,
        Text,
        Badge,
        Blur,
        Crop,
        Redact
    }

    private interface IUndoableAction
    {
        void Undo();
        void Redo();
    }

    private class StrokeAction : IUndoableAction
    {
        private readonly InkCanvas _canvas;
        private readonly Stroke _stroke;

        public StrokeAction(InkCanvas canvas, Stroke stroke)
        {
            _canvas = canvas;
            _stroke = stroke;
        }

        public void Undo() => _canvas.Strokes.Remove(_stroke);
        public void Redo() => _canvas.Strokes.Add(_stroke);
    }

    private class ElementAction : IUndoableAction
    {
        private readonly Canvas _canvas;
        private readonly UIElement _element;

        public ElementAction(Canvas canvas, UIElement element)
        {
            _canvas = canvas;
            _element = element;
        }

        public void Undo() => _canvas.Children.Remove(_element);
        public void Redo() => _canvas.Children.Add(_element);
    }

    private class BitmapMutationAction : IUndoableAction
    {
        private readonly ImageAnnotatorWindow _window;
        private readonly BitmapSource _oldBitmap;
        private readonly BitmapSource _newBitmap;

        public BitmapMutationAction(ImageAnnotatorWindow window, BitmapSource oldBitmap, BitmapSource newBitmap)
        {
            _window = window;
            _oldBitmap = oldBitmap;
            _newBitmap = newBitmap;
        }

        public void Undo() => _window.SetBaseBitmap(_oldBitmap);
        public void Redo() => _window.SetBaseBitmap(_newBitmap);
    }

    private sealed class DelegateAction(Action undo, Action redo) : IUndoableAction
    {
        public void Undo() => undo();
        public void Redo() => redo();
    }

    private readonly PasteCoordinator _paste;
    private readonly IntPtr _pasteTarget;
    private readonly bool _sensitive;
    private bool _exporting;

    private BitmapSource _currentBitmap = null!;
    private ActiveTool _currentTool = ActiveTool.Pen;
    private Color _currentColor = (Color)ColorConverter.ConvertFromString("#FF3B30"); // Default Red
    private double _currentStrokeThickness = 4.0;
    private int _stepCounter = 1;
    private double _zoom = 1.0;

    private readonly Stack<IUndoableAction> _undoStack = new();
    private readonly Stack<IUndoableAction> _redoStack = new();

    // Mouse drawing state
    private bool _isMouseDown;
    private Point _startPoint;
    private Shape? _previewShape;
    private Border? _previewMarquee;

    public ImageAnnotatorWindow(byte[] imageBytes, PasteCoordinator? paste = null, IntPtr? target = null, bool sensitive = false)
    {
        _paste = paste ?? new PasteCoordinator();
        _pasteTarget = target ?? PasteService.PreviousWindowHandle;
        _sensitive = sensitive;
        ImagePayload.Validate(imageBytes);
        InitializeComponent();
        InitializeColorPalette();

        var bitmap = ImageProcessingHelper.BytesToBitmapSource(imageBytes);
        if (bitmap == null)
        {
            throw new ArgumentException("Could not load image bytes into bitmap.", nameof(imageBytes));
        }

        SetBaseBitmap(bitmap);

        DrawingInkCanvas.StrokeCollected += DrawingInkCanvas_StrokeCollected;
        UpdateDrawingAttributes();
        UpdateUndoRedoState();
        Tool_Checked(ToolPen, new RoutedEventArgs());

        Loaded += (s, e) =>
        {
            // Initial zoom fit if image is large
            ZoomFit();
        };
    }

    private void SetBaseBitmap(BitmapSource bitmap)
    {
        _currentBitmap = bitmap;
        BaseImageView.Source = _currentBitmap;
        BaseImageView.Width = _currentBitmap.PixelWidth;
        BaseImageView.Height = _currentBitmap.PixelHeight;

        DrawingInkCanvas.Width = _currentBitmap.PixelWidth;
        DrawingInkCanvas.Height = _currentBitmap.PixelHeight;

        OverlayCanvas.Width = _currentBitmap.PixelWidth;
        OverlayCanvas.Height = _currentBitmap.PixelHeight;

        DrawingSurfaceGrid.Width = _currentBitmap.PixelWidth;
        DrawingSurfaceGrid.Height = _currentBitmap.PixelHeight;

        ImageDimensionsText.Text = $"{_currentBitmap.PixelWidth} × {_currentBitmap.PixelHeight} px";
    }

    private void InitializeColorPalette()
    {
        string[] colorHexes =
        {
            "#FF3B30", // Red
            "#FF9500", // Orange
            "#FFCC00", // Yellow
            "#34C759", // Green
            "#32ADE6", // Cyan
            "#007AFF", // Blue
            "#AF52DE", // Purple
            "#FF2D55", // Magenta
            "#FFFFFF", // White
            "#000000"  // Black
        };

        ColorPalettePanel.Children.Clear();

        foreach (var hex in colorHexes)
        {
            var col = (Color)ColorConverter.ConvertFromString(hex);
            var border = new Border
            {
                Width = 20,
                Height = 20,
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(col),
                BorderBrush = col == Colors.White ? Brushes.Gray : Brushes.Transparent,
                BorderThickness = new Thickness(1.5),
                Margin = new Thickness(3, 0, 3, 0),
                Cursor = Cursors.Hand,
                Tag = col
            };

            if (col == _currentColor)
            {
                border.BorderBrush = Brushes.DeepSkyBlue;
                border.BorderThickness = new Thickness(2.5);
            }

            border.MouseLeftButtonDown += (s, e) =>
            {
                _currentColor = (Color)((Border)s).Tag;
                foreach (Border b in ColorPalettePanel.Children)
                {
                    var c = (Color)b.Tag;
                    b.BorderBrush = c == _currentColor ? Brushes.DeepSkyBlue : (c == Colors.White ? Brushes.Gray : Brushes.Transparent);
                    b.BorderThickness = c == _currentColor ? new Thickness(2.5) : new Thickness(1.5);
                }
                UpdateDrawingAttributes();
            };

            ColorPalettePanel.Children.Add(border);
        }
    }

    private void UpdateDrawingAttributes()
    {
        if (DrawingInkCanvas == null) return;

        var da = new DrawingAttributes
        {
            Width = _currentStrokeThickness,
            Height = _currentStrokeThickness,
            FitToCurve = true,
            IgnorePressure = true
        };

        if (_currentTool == ActiveTool.Highlighter)
        {
            da.Color = Color.FromArgb(140, _currentColor.R, _currentColor.G, _currentColor.B);
            da.IsHighlighter = true;
            da.Width = Math.Max(12, _currentStrokeThickness * 3.5);
            da.Height = Math.Max(18, _currentStrokeThickness * 4.5);
        }
        else
        {
            da.Color = _currentColor;
            da.IsHighlighter = false;
        }

        DrawingInkCanvas.DefaultDrawingAttributes = da;
    }

    // ─── TOOL SELECTION ──────────────────────────────────────────────

    private void Tool_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton rb) return;

        if (rb == ToolPen) _currentTool = ActiveTool.Pen;
        else if (rb == ToolHighlighter) _currentTool = ActiveTool.Highlighter;
        else if (rb == ToolRectangle) _currentTool = ActiveTool.Rectangle;
        else if (rb == ToolEllipse) _currentTool = ActiveTool.Ellipse;
        else if (rb == ToolArrow) _currentTool = ActiveTool.Arrow;
        else if (rb == ToolLine) _currentTool = ActiveTool.Line;
        else if (rb == ToolText) _currentTool = ActiveTool.Text;
        else if (rb == ToolBadge) _currentTool = ActiveTool.Badge;
        else if (rb == ToolBlur) _currentTool = ActiveTool.Blur;
        else if (rb == ToolCrop) _currentTool = ActiveTool.Crop;
        else if (rb == ToolRedact) _currentTool = ActiveTool.Redact;

        if (StepBadgeResetPanel != null)
        {
            StepBadgeResetPanel.Visibility = _currentTool == ActiveTool.Badge ? Visibility.Visible : Visibility.Collapsed;
        }

        // InkCanvas is active for Pen and Highlighter
        if (DrawingInkCanvas != null && OverlayCanvas != null)
        {
            if (_currentTool == ActiveTool.Pen || _currentTool == ActiveTool.Highlighter)
            {
                DrawingInkCanvas.EditingMode = InkCanvasEditingMode.Ink;
                DrawingInkCanvas.IsHitTestVisible = true;
                OverlayCanvas.IsHitTestVisible = false;
                UpdateDrawingAttributes();
            }
            else
            {
                DrawingInkCanvas.EditingMode = InkCanvasEditingMode.None;
                DrawingInkCanvas.IsHitTestVisible = false;
                OverlayCanvas.IsHitTestVisible = true;
            }
        }

        UpdateStatusPrompt();
    }

    private void StrokeSize_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton rb) return;

        if (rb == Size2) _currentStrokeThickness = 2.0;
        else if (rb == Size4) _currentStrokeThickness = 4.0;
        else if (rb == Size8) _currentStrokeThickness = 8.0;
        else if (rb == Size16) _currentStrokeThickness = 16.0;

        UpdateDrawingAttributes();
    }

    private void ResetStepCounter_Click(object sender, RoutedEventArgs e)
    {
        _stepCounter = 1;
        StatusInfoText.Text = LocalizationManager.Instance["Annotator_StepResetStatus"];
    }

    private void UpdateStatusPrompt()
    {
        if (StatusInfoText == null) return;

        StatusInfoText.Text = _currentTool switch
        {
            ActiveTool.Pen => LocalizationManager.Instance["Annotator_StatusPen"],
            ActiveTool.Highlighter => LocalizationManager.Instance["Annotator_StatusHighlighter"],
            ActiveTool.Rectangle => LocalizationManager.Instance["Annotator_StatusRectangle"],
            ActiveTool.Ellipse => LocalizationManager.Instance["Annotator_StatusEllipse"],
            ActiveTool.Arrow => LocalizationManager.Instance["Annotator_StatusArrow"],
            ActiveTool.Line => LocalizationManager.Instance["Annotator_StatusLine"],
            ActiveTool.Text => LocalizationManager.Instance["Annotator_StatusText"],
            ActiveTool.Badge => LocalizationManager.Instance.Format("Annotator_StatusBadge", _stepCounter),
            ActiveTool.Blur => LocalizationManager.Instance["Annotator_StatusBlur"],
            ActiveTool.Redact => LocalizationManager.Instance["Annotator_StatusRedact"],
            ActiveTool.Crop => LocalizationManager.Instance["Annotator_StatusCrop"],
            _ => LocalizationManager.Instance["Annotator_StatusDefault"]
        };
    }

    // ─── INK STROKE EVENTS ───────────────────────────────────────────

    private void DrawingInkCanvas_StrokeCollected(object sender, InkCanvasStrokeCollectedEventArgs e)
    {
        PushAction(new StrokeAction(DrawingInkCanvas, e.Stroke));
    }

    // ─── OVERLAY CANVAS DRAWING (SHAPES, ARROWS, BLUR, CROP) ─────────

    private void OverlayCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _startPoint = e.GetPosition(OverlayCanvas);
        _isMouseDown = true;
        OverlayCanvas.CaptureMouse();

        if (_currentTool == ActiveTool.Text)
        {
            CreateTextBoxAt(_startPoint);
            _isMouseDown = false;
            OverlayCanvas.ReleaseMouseCapture();
            return;
        }

        if (_currentTool == ActiveTool.Badge)
        {
            CreateStepBadgeAt(_startPoint);
            _isMouseDown = false;
            OverlayCanvas.ReleaseMouseCapture();
            return;
        }

        if (_currentTool is ActiveTool.Blur or ActiveTool.Crop or ActiveTool.Redact)
        {
            _previewMarquee = new Border
            {
                BorderBrush = _currentTool == ActiveTool.Blur ? Brushes.DeepSkyBlue : Brushes.LimeGreen,
                BorderThickness = new Thickness(2),
                Background = _currentTool == ActiveTool.Blur ? new SolidColorBrush(Color.FromArgb(60, 0, 150, 255)) : new SolidColorBrush(Color.FromArgb(40, 0, 255, 0)),
                CornerRadius = new CornerRadius(1)
            };
            Canvas.SetLeft(_previewMarquee, _startPoint.X);
            Canvas.SetTop(_previewMarquee, _startPoint.Y);
            OverlayCanvas.Children.Add(_previewMarquee);
            return;
        }

        // Vector Shapes
        switch (_currentTool)
        {
            case ActiveTool.Rectangle:
                _previewShape = new Rectangle
                {
                    Stroke = new SolidColorBrush(_currentColor),
                    StrokeThickness = _currentStrokeThickness,
                    RadiusX = 4,
                    RadiusY = 4
                };
                break;

            case ActiveTool.Ellipse:
                _previewShape = new Ellipse
                {
                    Stroke = new SolidColorBrush(_currentColor),
                    StrokeThickness = _currentStrokeThickness
                };
                break;

            case ActiveTool.Line:
                _previewShape = new Line
                {
                    Stroke = new SolidColorBrush(_currentColor),
                    StrokeThickness = _currentStrokeThickness,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    X1 = _startPoint.X,
                    Y1 = _startPoint.Y,
                    X2 = _startPoint.X,
                    Y2 = _startPoint.Y
                };
                break;

            case ActiveTool.Arrow:
                _previewShape = CreateArrowPath(_startPoint, _startPoint, _currentColor, _currentStrokeThickness);
                break;
        }

        if (_previewShape != null)
        {
            if (_previewShape is not Line && _previewShape is not ShapePath)
            {
                Canvas.SetLeft(_previewShape, _startPoint.X);
                Canvas.SetTop(_previewShape, _startPoint.Y);
            }
            OverlayCanvas.Children.Add(_previewShape);
        }
    }

    private void OverlayCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isMouseDown) return;

        var currentPoint = e.GetPosition(OverlayCanvas);

        // Clamp inside image bounds
        currentPoint.X = Math.Max(0, Math.Min(currentPoint.X, OverlayCanvas.Width));
        currentPoint.Y = Math.Max(0, Math.Min(currentPoint.Y, OverlayCanvas.Height));

        double x = Math.Min(_startPoint.X, currentPoint.X);
        double y = Math.Min(_startPoint.Y, currentPoint.Y);
        double w = Math.Abs(currentPoint.X - _startPoint.X);
        double h = Math.Abs(currentPoint.Y - _startPoint.Y);

        if (_previewMarquee != null)
        {
            Canvas.SetLeft(_previewMarquee, x);
            Canvas.SetTop(_previewMarquee, y);
            _previewMarquee.Width = w;
            _previewMarquee.Height = h;
            return;
        }

        if (_previewShape != null)
        {
            if (_previewShape is Line line)
            {
                line.X2 = currentPoint.X;
                line.Y2 = currentPoint.Y;
            }
            else if (_previewShape is ShapePath)
            {
                OverlayCanvas.Children.Remove(_previewShape);
                _previewShape = CreateArrowPath(_startPoint, currentPoint, _currentColor, _currentStrokeThickness);
                OverlayCanvas.Children.Add(_previewShape);
            }
            else
            {
                Canvas.SetLeft(_previewShape, x);
                Canvas.SetTop(_previewShape, y);
                _previewShape.Width = w;
                _previewShape.Height = h;
            }
        }
    }

    private void OverlayCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isMouseDown) return;
        _isMouseDown = false;
        OverlayCanvas.ReleaseMouseCapture();

        var endPoint = e.GetPosition(OverlayCanvas);
        endPoint.X = Math.Max(0, Math.Min(endPoint.X, OverlayCanvas.Width));
        endPoint.Y = Math.Max(0, Math.Min(endPoint.Y, OverlayCanvas.Height));

        double x = Math.Min(_startPoint.X, endPoint.X);
        double y = Math.Min(_startPoint.Y, endPoint.Y);
        double w = Math.Abs(endPoint.X - _startPoint.X);
        double h = Math.Abs(endPoint.Y - _startPoint.Y);

        if (_previewMarquee != null)
        {
            OverlayCanvas.Children.Remove(_previewMarquee);
            _previewMarquee = null;

            if (w > 4 && h > 4)
            {
                var rect = new Int32Rect((int)x, (int)y, (int)w, (int)h);

                if (_currentTool == ActiveTool.Blur)
                {
                    ApplyPixelateRect(rect);
                }
                else if (_currentTool == ActiveTool.Crop)
                {
                    ApplyCropRect(rect);
                }
                else if (_currentTool == ActiveTool.Redact)
                {
                    var cover = new Rectangle { Width = rect.Width, Height = rect.Height, Fill = Brushes.Black };
                    Canvas.SetLeft(cover, rect.X); Canvas.SetTop(cover, rect.Y);
                    OverlayCanvas.Children.Add(cover); PushAction(new ElementAction(OverlayCanvas, cover));
                }
            }
            return;
        }

        if (_previewShape != null)
        {
            if (w > 3 || h > 3 || _previewShape is Line || _previewShape is ShapePath)
            {
                PushAction(new ElementAction(OverlayCanvas, _previewShape));
            }
            else
            {
                OverlayCanvas.Children.Remove(_previewShape);
            }
            _previewShape = null;
        }
    }

    // ─── SHAPE & ARROW CREATION HELPERS ──────────────────────────────

    private static ShapePath CreateArrowPath(Point start, Point end, Color color, double thickness)
    {
        var vx = end.X - start.X;
        var vy = end.Y - start.Y;
        var length = Math.Sqrt(vx * vx + vy * vy);

        var path = new ShapePath
        {
            Stroke = new SolidColorBrush(color),
            Fill = new SolidColorBrush(color),
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };

        if (length < 5) return path;

        // Unit vector along line
        var ux = vx / length;
        var uy = vy / length;

        // Normal vector
        var nx = -uy;
        var ny = ux;

        double headSize = Math.Max(14, thickness * 3.2);
        double headWidth = headSize * 0.55;

        // Base of arrowhead
        var bx = end.X - ux * headSize;
        var by = end.Y - uy * headSize;

        // Arrow head corner points
        var p1 = new Point(bx + nx * headWidth, by + ny * headWidth);
        var p2 = new Point(bx - nx * headWidth, by - ny * headWidth);

        var geometry = new PathGeometry();

        // Shaft line
        var shaftFigure = new PathFigure { StartPoint = start, IsClosed = false };
        shaftFigure.Segments.Add(new LineSegment(new Point(bx, by), true));
        geometry.Figures.Add(shaftFigure);

        // Arrow head triangle
        var headFigure = new PathFigure { StartPoint = end, IsClosed = true, IsFilled = true };
        headFigure.Segments.Add(new LineSegment(p1, true));
        headFigure.Segments.Add(new LineSegment(p2, true));
        geometry.Figures.Add(headFigure);

        path.Data = geometry;
        return path;
    }

    private void CreateTextBoxAt(Point pt)
    {
        var container = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(200, 25, 25, 25)),
            BorderBrush = new SolidColorBrush(_currentColor),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 4, 6, 4),
            MinWidth = 80
        };

        var textBox = new TextBox
        {
            Foreground = new SolidColorBrush(_currentColor),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            FontSize = Math.Max(14, _currentStrokeThickness * 3.5),
            FontWeight = FontWeights.Bold,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            CaretBrush = new SolidColorBrush(_currentColor),
            MinWidth = 70
        };

        container.Child = textBox;

        Canvas.SetLeft(container, pt.X);
        Canvas.SetTop(container, pt.Y);
        OverlayCanvas.Children.Add(container);

        textBox.Loaded += (s, e) =>
        {
            textBox.Focus();
        };

        bool registered = false;
        string previousText = "";
        textBox.LostFocus += (s, e) =>
        {
            if (!OverlayCanvas.Children.Contains(container)) return;
            if (string.IsNullOrWhiteSpace(textBox.Text))
            {
                OverlayCanvas.Children.Remove(container);
                if (registered)
                {
                    var oldText = previousText;
                    PushAction(new DelegateAction(() => { textBox.Text = oldText; OverlayCanvas.Children.Add(container); },
                        () => OverlayCanvas.Children.Remove(container)));
                }
            }
            else if (!registered)
            {
                PushAction(new ElementAction(OverlayCanvas, container));
                registered = true;
            }
            else if (textBox.Text != previousText)
            {
                var oldText = previousText; var newText = textBox.Text;
                PushAction(new DelegateAction(() => textBox.Text = oldText, () => textBox.Text = newText));
            }
            previousText = textBox.Text;
        };

        textBox.KeyDown += (s, e) =>
        {
            if (e.Key == Key.Escape)
            {
                OverlayCanvas.Children.Remove(container);
            }
        };
    }

    private void CreateStepBadgeAt(Point pt)
    {
        double diameter = Math.Max(26, _currentStrokeThickness * 5.5);
        int step = _stepCounter++;

        var grid = new Grid
        {
            Width = diameter,
            Height = diameter
        };

        var ellipse = new Ellipse
        {
            Fill = new SolidColorBrush(_currentColor),
            Stroke = Brushes.White,
            StrokeThickness = 2,
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 6,
                ShadowDepth = 2,
                Opacity = 0.4
            }
        };

        var text = new TextBlock
        {
            Text = step.ToString(),
            Foreground = _currentColor == Colors.White ? Brushes.Black : Brushes.White,
            FontWeight = FontWeights.Bold,
            FontSize = diameter * 0.52,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        grid.Children.Add(ellipse);
        grid.Children.Add(text);

        Canvas.SetLeft(grid, pt.X - diameter / 2);
        Canvas.SetTop(grid, pt.Y - diameter / 2);

        OverlayCanvas.Children.Add(grid);
        PushAction(new ElementAction(OverlayCanvas, grid));

        UpdateStatusPrompt();
    }

    // ─── BLUR / PIXELATE & CROP ──────────────────────────────────────

    private void ApplyPixelateRect(Int32Rect rect)
    {
        var oldBitmap = _currentBitmap;
        var pixelated = ImageProcessingHelper.ApplyPixelate(_currentBitmap, rect, 14);
        SetBaseBitmap(pixelated);
        PushAction(new BitmapMutationAction(this, oldBitmap, pixelated));
        StatusInfoText.Text = LocalizationManager.Instance["Annotator_StatusPixelated"];
    }

    private void ApplyCropRect(Int32Rect rect)
    {
        var oldBitmap = _currentBitmap;
        var cropped = ImageProcessingHelper.CropBitmap(_currentBitmap, rect);

        var elements = OverlayCanvas.Children.Cast<UIElement>().Select(element =>
        {
            var before = element.RenderTransform.Clone();
            var after = new TransformGroup(); after.Children.Add(before.Clone());
            after.Children.Add(new TranslateTransform(-rect.X, -rect.Y));
            return (element, before, after);
        }).ToArray();
        var strokes = DrawingInkCanvas.Strokes.Select(stroke =>
        {
            var before = stroke.StylusPoints.Clone(); var translated = stroke.Clone();
            translated.Transform(new Matrix(1, 0, 0, 1, -rect.X, -rect.Y), false);
            var after = translated.StylusPoints.Clone();
            return (stroke, before, after);
        }).ToArray();
        void Restore(bool redo)
        {
            SetBaseBitmap(redo ? cropped : oldBitmap);
            foreach (var item in elements) item.element.RenderTransform = redo ? item.after.Clone() : item.before.Clone();
            foreach (var item in strokes) item.stroke.StylusPoints = (redo ? item.after : item.before).Clone();
        }
        Restore(true);
        PushAction(new DelegateAction(() => Restore(false), () => Restore(true)));
        StatusInfoText.Text = LocalizationManager.Instance.Format("Annotator_StatusCropped", cropped.PixelWidth, cropped.PixelHeight);
        ZoomFit();
    }

    // ─── UNDO / REDO ─────────────────────────────────────────────────

    private void PushAction(IUndoableAction action)
    {
        _undoStack.Push(action);
        _redoStack.Clear();
        UpdateUndoRedoState();
    }

    private void Undo_Click(object sender, RoutedEventArgs e)
    {
        if (_undoStack.Count > 0)
        {
            var action = _undoStack.Pop();
            action.Undo();
            _redoStack.Push(action);
            UpdateUndoRedoState();
        }
    }

    private void Redo_Click(object sender, RoutedEventArgs e)
    {
        if (_redoStack.Count > 0)
        {
            var action = _redoStack.Pop();
            action.Redo();
            _undoStack.Push(action);
            UpdateUndoRedoState();
        }
    }

    private void UpdateUndoRedoState()
    {
        if (BtnUndo != null) BtnUndo.IsEnabled = _undoStack.Count > 0;
        if (BtnRedo != null) BtnRedo.IsEnabled = _redoStack.Count > 0;
    }

    // ─── ZOOM & PAN ──────────────────────────────────────────────────

    private void SetZoom(double zoom)
    {
        _zoom = Math.Clamp(zoom, 0.1, 5.0);
        CanvasScaleTransform.ScaleX = _zoom;
        CanvasScaleTransform.ScaleY = _zoom;
        TxtZoomLevel.Text = $"{Math.Round(_zoom * 100)}%";
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e) => SetZoom(_zoom * 1.25);
    private void ZoomOut_Click(object sender, RoutedEventArgs e) => SetZoom(_zoom / 1.25);
    private void Zoom100_Click(object sender, RoutedEventArgs e) => SetZoom(1.0);

    private void ZoomFit_Click(object sender, RoutedEventArgs e) => ZoomFit();

    private void ZoomFit()
    {
        if (_currentBitmap == null) return;
        double availableW = CanvasScrollViewer.ActualWidth - 60;
        double availableH = CanvasScrollViewer.ActualHeight - 60;

        if (availableW <= 0 || availableH <= 0)
        {
            availableW = 850;
            availableH = 500;
        }

        double scaleX = availableW / _currentBitmap.PixelWidth;
        double scaleY = availableH / _currentBitmap.PixelHeight;
        double fitZoom = Math.Min(1.0, Math.Min(scaleX, scaleY));

        SetZoom(fitZoom);
    }

    private void ScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (e.Delta > 0) SetZoom(_zoom * 1.15);
            else SetZoom(_zoom / 1.15);
            e.Handled = true;
        }
    }

    // ─── RENDERING & OUTPUT ──────────────────────────────────────────

    /// <summary>
    /// Renders the composite image (base bitmap + ink strokes + overlay elements)
    /// to a high-resolution BitmapSource.
    /// </summary>
    public BitmapSource RenderFinalImage()
    {
        int width = _currentBitmap.PixelWidth;
        int height = _currentBitmap.PixelHeight;

        var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);

        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            // 1. Draw base bitmap
            dc.DrawImage(_currentBitmap, new Rect(0, 0, width, height));
        }
        rtb.Render(dv);

        // 2. Render InkCanvas
        if (DrawingInkCanvas.Strokes.Count > 0)
        {
            rtb.Render(DrawingInkCanvas);
        }

        // 3. Render OverlayCanvas
        if (OverlayCanvas.Children.Count > 0)
        {
            rtb.Render(OverlayCanvas);
        }

        rtb.Freeze();
        return rtb;
    }

    public byte[] RenderFinalImageBytes()
    {
        var bitmap = RenderFinalImage();
        return ImageProcessingHelper.BitmapSourceToBytes(bitmap);
    }

    private async void CopyClipboard_Click(object sender, RoutedEventArgs e)
    {
        if (_exporting) return;
        _exporting = true;
        try
        {
            await _paste.CopyAsync(new ClipEntry { ContentType = ClipContentType.Image, BlobContent = RenderFinalImageBytes(), IsPassword = _sensitive }, saveToHistory: true);
            Close();
        }
        catch (Exception ex)
        {
            LogService.Error("Failed to copy annotated image to clipboard", ex);
            MessageBox.Show(LocalizationManager.Instance.Format("Annotator_ErrorCopy", ex.Message), LocalizationManager.Instance["Common_Error"], MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { _exporting = false; }
    }

    private async void PasteDirect_Click(object sender, RoutedEventArgs e)
    {
        if (_exporting) return;
        _exporting = true;
        try
        {
            await _paste.PasteAsync([new ClipEntry { ContentType = ClipContentType.Image, BlobContent = RenderFinalImageBytes(), IsPassword = _sensitive }], _pasteTarget, Hide);
            Close();
        }
        catch (Exception ex)
        {
            LogService.Error("Failed to paste direct annotated image", ex);
            MessageBox.Show(LocalizationManager.Instance.Format("Annotator_ErrorPasteDirect", ex.Message), LocalizationManager.Instance["Common_Error"], MessageBoxButton.OK, MessageBoxImage.Error);
            Show();
        }
        finally { _exporting = false; }
    }

    private void SaveFile_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var sfd = new SaveFileDialog
            {
                Title = LocalizationManager.Instance["Annotator_SaveDialogTitle"],
                Filter = LocalizationManager.Instance["Annotator_ImageFilter"],
                DefaultExt = ".png",
                FileName = $"Annotazione_{DateTime.Now:yyyyMMdd_HHmmss}.png"
            };

            if (sfd.ShowDialog() == true)
            {
                var bitmap = RenderFinalImage();
                var jpeg = System.IO.Path.GetExtension(sfd.FileName).Equals(".jpg", StringComparison.OrdinalIgnoreCase)
                    || System.IO.Path.GetExtension(sfd.FileName).Equals(".jpeg", StringComparison.OrdinalIgnoreCase);
                File.WriteAllBytes(sfd.FileName, ImagePayload.EncodeForFile(bitmap, jpeg));
                StatusInfoText.Text = LocalizationManager.Instance.Format("Annotator_ImageSavedIn", System.IO.Path.GetFileName(sfd.FileName));
            }
        }
        catch (Exception ex)
        {
            LogService.Error("Failed to save annotated image to file", ex);
            MessageBox.Show(LocalizationManager.Instance.Format("Annotator_ErrorSaveFile", ex.Message), LocalizationManager.Instance["Common_Error"], MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // ─── KEYBOARD SHORTCUTS ──────────────────────────────────────────

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is TextBox) return;
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (e.Key == Key.Z)
            {
                Undo_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
            else if (e.Key == Key.Y)
            {
                Redo_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
            else if (e.Key == Key.C)
            {
                CopyClipboard_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
            else if (e.Key == Key.S)
            {
                SaveFile_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
            else if (e.Key == Key.OemPlus || e.Key == Key.Add)
            {
                ZoomIn_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
            else if (e.Key == Key.OemMinus || e.Key == Key.Subtract)
            {
                ZoomOut_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
        }
        else if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            if (e.Key == Key.V)
            {
                PasteDirect_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
        }
        else if (Keyboard.Modifiers == ModifierKeys.None)
        {
            if (e.Key == Key.Escape)
            {
                Close();
                e.Handled = true;
            }
            else if (e.Key == Key.Enter && !_isMouseDown)
            {
                CopyClipboard_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
            else if (e.Key == Key.P) { ToolPen.IsChecked = true; e.Handled = true; }
            else if (e.Key == Key.H) { ToolHighlighter.IsChecked = true; e.Handled = true; }
            else if (e.Key == Key.R) { ToolRectangle.IsChecked = true; e.Handled = true; }
            else if (e.Key == Key.C) { ToolEllipse.IsChecked = true; e.Handled = true; }
            else if (e.Key == Key.A) { ToolArrow.IsChecked = true; e.Handled = true; }
            else if (e.Key == Key.L) { ToolLine.IsChecked = true; e.Handled = true; }
            else if (e.Key == Key.T) { ToolText.IsChecked = true; e.Handled = true; }
            else if (e.Key == Key.D1 || e.Key == Key.NumPad1) { ToolBadge.IsChecked = true; e.Handled = true; }
            else if (e.Key == Key.B) { ToolBlur.IsChecked = true; e.Handled = true; }
            else if (e.Key == Key.X) { ToolCrop.IsChecked = true; e.Handled = true; }
        }
    }
}
