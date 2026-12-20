# Precision engineering workstation

Keep the physical model visible and the working controls compact. Use a labelled field for each engineering quantity, show its unit beside the label and retain the distinction between a mixed value, an empty value and zero.

## Resource ownership

[App.xaml](../../src/Presentation/Desktop/App.xaml) loads WPF UI and [Workstation.xaml](../../src/Presentation/Desktop/Themes/Workstation.xaml). At startup the application applies the palette and then loads [Controls.xaml](../../src/Presentation/Desktop/Themes/Controls.xaml) so implicit styles inherit the Fluent templates. Views reference shared sizes with StaticResource and live brushes with DynamicResource. Keep layout structure and binding paths in each feature view. Register reusable dimensions and spacing in the workstation dictionary.

| Role | Light | Dark |
|---|---|---|
| Chrome | #F5F6F8 | #181A1E |
| Pane | #FFFFFF | #22252A |
| Ink | #203043 | #E1E7EE |
| Rule | #CCD3DC | #414852 |
| FocusLine | #28689F | #82BBEF |
| Selected geometry | #176BAD | #79C1FF |
| Problem | #B42323 | #FF9898 |

The two palettes must expose identical keys. Keep selection dashes, support symbols, text labels and numerical values alongside color. Engineering data colors remain independent of the interface theme.

## Provisional dimensions

Prefer Segoe UI Variable Text with a Segoe UI fallback. Body text is 13 DIP, captions and table text 12 DIP, section headings 14 DIP semibold. Use 4, 8, 12 and 16 DIP spacing, with a 2 DIP half-gap on each side of repeated rows. Inputs have a 28 DIP minimum for single-line entry, the toolbar a 36 DIP minimum and result rows a 26 DIP pitch. Use a 1 DIP rule and a corner radius up to 4 DIP. Prefer 16 to 20 DIP outlined icons.

## Verification

EngineeringViewsShareWorkstationTokens checks both palettes and feature-view literals. The Blank exercise checks toolbar navigation, live palette changes, explorer docking and a 28 DIP input. Tables checks realized row backgrounds, height and pitch. Forms traverses every registered form to Close. Use Light and Dark capture names. BlankDpi144 and BlankDpi192 request additional raster output at 150% and 200%. These exercise drawing at higher resolution. Verify live Windows scaling and moving between monitors separately before finalizing dimensions.

## Windows verification on 2026-12-20

The Release build had zero warnings and errors. All 97 architecture and 277 verification tests passed. Eight regression artifacts matched byte for byte. The two-theme exercise produced 174 nonempty captures across Blank, Editor, Forms, Tables, Building and BuildingMembers, including Blank raster variants at 1260 x 800, 1890 x 1200 and 2520 x 1600. The measured drawing input height was 28 DIP. Result rows measured 26 DIP in both height and spacing at standard scaling. The absolute tolerance was 0.01 DIP with no relative allowance. The keyboard exercises checked drawing controls and reaching Close in forms and tables.
