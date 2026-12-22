/**
 * Colors of the current Angular Material theme, for code that cannot use CSS (Chart.js draws on a <canvas>).
 *
 * The theme defines CSS variables (--mat-sys-primary...). Their raw value can be
 * "light-dark(#005cbb, #abc7ff)", which Chart.js does not understand. So every variable is put
 * into the color of a hidden element, and the browser returns the final color ("rgb(0, 92, 187)")
 * for the current light or dark mode.
 *
 * The colors are read only when a chart is created. A chart already on the screen does not change
 * by itself when the theme changes (#31): the page has to build its charts again when
 * UserSettingsService.isDark changes (see AdminDashboardComponent). The color scheme on <html>
 * must already be set at that moment; UserSettingsService sets it before it changes isDark.
 */
export interface ThemeColors {
  primary: string;
  secondary: string;
  error: string;
  /** main text (legend) */
  text: string;
  /** less important text (axis labels) */
  textMuted: string;
  /** thin lines (chart grid) */
  grid: string;
  fontFamily: string;
}

export function readThemeColors(): ThemeColors {
  const probe = document.createElement('span');
  probe.style.display = 'none';
  document.body.appendChild(probe);

  const resolve = (variable: string): string => {
    probe.style.color = `var(${variable})`;
    return getComputedStyle(probe).color;
  };

  const colors: ThemeColors = {
    primary: resolve('--mat-sys-primary'),
    secondary: resolve('--mat-sys-secondary'),
    error: resolve('--mat-sys-error'),
    text: resolve('--mat-sys-on-surface'),
    textMuted: resolve('--mat-sys-on-surface-variant'),
    grid: resolve('--mat-sys-outline-variant'),
    fontFamily: getComputedStyle(document.body).fontFamily
  };

  probe.remove();
  return colors;
}
