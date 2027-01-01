// Test-only pure contrast calculations for three already verified theme roles.
// No WPF, file access, product code or universal accessibility certification.
internal readonly record struct ThemeRgb(byte Red,byte Green,byte Blue);
internal readonly record struct ThemeContrastMeasurement(string Name,double Ratio,double Minimum)
{
 internal bool Passed=>Ratio>=Minimum;
}
internal static class ThemeResourceContrast
{
 static double Luminance(ThemeRgb color)
 {
  static double L(byte channel){double c=channel/255.0;return c<=0.04045?c/12.92:Math.Pow((c+0.055)/1.055,2.4);}
  return 0.2126*L(color.Red)+0.7152*L(color.Green)+0.0722*L(color.Blue);
 }
 internal static double Ratio(ThemeRgb foreground,ThemeRgb background)
 {
  double f=Luminance(foreground),b=Luminance(background);
  return (Math.Max(f,b)+0.05)/(Math.Min(f,b)+0.05);
 }
 internal static ThemeContrastMeasurement[] Measure(string mode,ThemeRgb subtle,ThemeRgb baseBackground,ThemeRgb surface,ThemeRgb selection)
 {
  if(mode is not ("light" or "dark"))throw new ArgumentException("Expected Light or Dark theme",nameof(mode));
  // Normal text roles use 4.5:1; the selected separator is decorative (3:1 heuristic).
  return [new($"{mode} breadcrumb/Base resource contrast at least 4.5",Ratio(subtle,baseBackground),4.5),
          new($"{mode} Notes hint and timestamp/Surface resource contrast at least 4.5",Ratio(subtle,surface),4.5),
          new($"{mode} decorative separator/Selection resource contrast at least 3",Ratio(subtle,selection),3.0)];
 }
}
