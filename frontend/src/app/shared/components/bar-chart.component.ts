import { AfterViewInit, Component, ElementRef, Input, OnChanges, OnDestroy, SimpleChanges, ViewChild } from '@angular/core';
import { Chart, type ChartConfiguration } from 'chart.js/auto';

/**
 * Envoltorio ligero sobre Chart.js (ng2-charts no es compatible con Angular 21 todavía).
 * Dibuja una barra horizontal simple a partir de etiquetas + valores.
 */
@Component({
  selector: 'app-bar-chart',
  standalone: true,
  template: `<div class="bar-chart-wrap"><canvas #canvas></canvas></div>`,
  styles: [`
    .bar-chart-wrap { position: relative; height: var(--chart-height, 220px); }
    canvas { width: 100% !important; height: 100% !important; }
  `]
})
export class BarChartComponent implements AfterViewInit, OnChanges, OnDestroy {
  @Input() labels: string[] = [];
  @Input() data: number[] = [];
  @Input() color = '#1849a9';

  @ViewChild('canvas') private readonly canvasRef!: ElementRef<HTMLCanvasElement>;
  private chart: Chart | null = null;

  ngAfterViewInit(): void {
    this.render();
  }

  ngOnChanges(changes: SimpleChanges): void {
    if ((changes['labels'] || changes['data']) && this.chart) {
      this.render();
    }
  }

  ngOnDestroy(): void {
    this.chart?.destroy();
  }

  private render(): void {
    if (!this.canvasRef) {
      return;
    }
    this.chart?.destroy();

    const config: ChartConfiguration = {
      type: 'bar',
      data: {
        labels: this.labels,
        datasets: [{
          data: this.data,
          backgroundColor: this.color,
          borderRadius: 6,
          maxBarThickness: 28
        }]
      },
      options: {
        indexAxis: 'y',
        responsive: true,
        maintainAspectRatio: false,
        plugins: { legend: { display: false } },
        scales: {
          x: { beginAtZero: true, ticks: { precision: 0 }, grid: { color: '#eef0f3' } },
          y: { grid: { display: false } }
        }
      }
    };

    this.chart = new Chart(this.canvasRef.nativeElement, config);
  }
}
