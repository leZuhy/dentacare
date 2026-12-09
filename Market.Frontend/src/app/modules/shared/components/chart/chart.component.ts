import {
  AfterViewInit,
  Component,
  ElementRef,
  Input,
  NgZone,
  OnChanges,
  OnDestroy,
  ViewChild,
  inject
} from '@angular/core';
import {
  BarController,
  BarElement,
  CategoryScale,
  Chart,
  ChartConfiguration,
  Legend,
  LinearScale,
  Tooltip
} from 'chart.js';
import { readThemeColors } from '../../utils/theme-colors';

// Only the parts the app uses (bar charts), so the rest of Chart.js is not in the bundle.
// A new chart type (e.g. line) needs its controller and element here.
Chart.register(BarController, BarElement, CategoryScale, LinearScale, Legend, Tooltip);

/**
 * Small wrapper around Chart.js: the page gives a config, this component draws it on a <canvas>.
 *
 *   <app-chart [config]="appointmentsChart" [ariaLabel]="'...' | translate" />
 *
 * The chart is created after the <canvas> exists (ngAfterViewInit), created again when the
 * config changes (ngOnChanges) and destroyed with the component (ngOnDestroy).
 * Text, grid and font colors come from the current theme (readThemeColors); series colors
 * are chosen by the page, also from readThemeColors.
 * Height comes from the CSS of this component; the width follows the parent.
 */
@Component({
  selector: 'app-chart',
  standalone: false,
  templateUrl: './chart.component.html',
  styleUrl: './chart.component.scss'
})
export class ChartComponent implements AfterViewInit, OnChanges, OnDestroy {
  @Input({ required: true }) config!: ChartConfiguration;
  /** text for screen readers (a canvas has no text of its own) */
  @Input() ariaLabel = '';

  @ViewChild('canvas') private canvas?: ElementRef<HTMLCanvasElement>;

  private zone = inject(NgZone);
  private chart?: Chart;

  ngAfterViewInit(): void {
    this.render();
  }

  ngOnChanges(): void {
    // the first ngOnChanges runs before the canvas exists; ngAfterViewInit draws then
    if (this.canvas) {
      this.render();
    }
  }

  ngOnDestroy(): void {
    this.chart?.destroy();
  }

  private render(): void {
    this.chart?.destroy();

    const theme = readThemeColors();
    // defaults for every chart: legend and axis text, grid lines, font
    Chart.defaults.color = theme.textMuted;
    Chart.defaults.borderColor = theme.grid;
    Chart.defaults.font.family = theme.fontFamily;
    Chart.defaults.plugins.legend.labels.color = theme.text;

    // Chart.js animations do not change Angular data, so they run outside Angular
    // (otherwise every animation frame would start change detection)
    this.zone.runOutsideAngular(() => {
      this.chart = new Chart(this.canvas!.nativeElement, {
        ...this.config,
        options: { responsive: true, maintainAspectRatio: false, ...this.config.options }
      });
    });
  }
}
