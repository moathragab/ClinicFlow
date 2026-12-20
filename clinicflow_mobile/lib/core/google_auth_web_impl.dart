import 'package:google_sign_in_web/web_only.dart' as web_only;
import 'package:material_ui/material_ui.dart';

final Map<String, web_only.GSIButtonConfiguration> _configs = {};
final Map<String, Widget> _cachedButtons = {};

Widget buildGoogleWebSignInButton({bool isArabic = false}) {
  final locale = isArabic ? 'ar' : 'en';
  return _cachedButtons.putIfAbsent(locale, () {
    // Cache both the configuration instance and wrapper widget per locale so
    // frequent palette/hover rebuilds do not mutate GSIButtonConfiguration.hashCode
    // inside google_sign_in_web and recreate the underlying Google iframe.
    final config = _configs.putIfAbsent(
      locale,
      () => web_only.GSIButtonConfiguration(
        theme: web_only.GSIButtonTheme.filledBlack,
        size: web_only.GSIButtonSize.large,
        shape: web_only.GSIButtonShape.pill,
        text: web_only.GSIButtonText.continueWith,
        minimumWidth: 260,
        locale: locale,
      ),
    );
    return SizedBox(
      key: ValueKey('gsi-web-slot-$locale'),
      height: 44,
      child: Center(
        child: RepaintBoundary(
          child: web_only.renderButton(configuration: config),
        ),
      ),
    );
  });
}
