// GitHub Informer page script: keeps the light/dark theme and its toggle working across Blazor enhanced navigation,
// and draws the ECharts charts the server embeds as JSON in [data-chart] elements.
// theme.js (in <head>) applies the stored or preferred theme before first paint and provides initThemeToggle().
// Chart colours come from the per-theme CSS variables in dashboard.css, so themes live only in CSS.
(function () {
  'use strict';

  var charts = [];
  var renderedTheme = null;

  function cssVar(name, el) {
    return getComputedStyle(el || document.documentElement).getPropertyValue(name).trim();
  }

  function currentTheme() {
    return document.documentElement.getAttribute('data-theme') === 'dark' ? 'dark' : 'light';
  }

  // Enhanced navigation merges the new page into the DOM and can reset <html> attributes; re-apply the stored theme.
  function applyStoredTheme() {
    var theme = null;
    try { theme = localStorage.getItem('theme'); } catch (e) { }
    if (theme !== 'light' && theme !== 'dark') {
      theme = window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
    }
    document.documentElement.setAttribute('data-theme', theme);
    document.documentElement.setAttribute('data-bs-theme', theme);
  }

  // Swap the button for a listener-free copy before binding, so the toggle is bound exactly once per page
  // whether enhanced navigation kept the old element (with its listener) or rendered a fresh, empty one.
  function bindThemeToggle() {
    var btn = document.getElementById('theme-toggle');
    if (!btn || typeof initThemeToggle !== 'function') return;
    btn.replaceWith(btn.cloneNode(false));
    initThemeToggle();
  }

  // Kind: "line" (smooth with area, the Overview's 30-day trends), "bar" (counts per time slot) or "step" (a running
  // total, which may dip below zero: a dashed zero line marks the baseline). Null values draw nothing, so the
  // empty end of an ongoing period stays blank across the tile's full width.
  function sparkOption(el) {
    var values = JSON.parse(el.dataset.series || '[]');
    var kind = el.dataset.kind || 'line';
    var color = cssVar('--fam', el) || cssVar('--ui-accent');
    var series = { data: values, symbol: 'none', lineStyle: { width: 2, color: color }, itemStyle: { color: color } };
    if (kind === 'bar') {
      series.type = 'bar';
      series.barCategoryGap = '25%';
    } else if (kind === 'step') {
      series.type = 'line';
      series.step = 'end';
      series.markLine = { silent: true, symbol: 'none', label: { show: false }, lineStyle: { color: cssVar('--ui-muted'), type: 'dashed', width: 1 }, data: [{ yAxis: 0 }] };
    } else {
      series.type = 'line';
      series.smooth = true;
      series.connectNulls = true;
      series.areaStyle = { color: color, opacity: 0.2 };
    }
    return {
      animation: false,
      grid: { left: 0, right: 0, top: 2, bottom: 2 },
      xAxis: { type: 'category', show: false, boundaryGap: kind === 'bar', data: values.map(function (_, i) { return i; }) },
      yAxis: {
        type: 'value', show: false,
        min: function (v) { return Math.min(0, v.min); },
        max: function (v) { return Math.max(1, v.max); },
      },
      series: [series],
    };
  }

  // The Activity flow chart: bars per time slot on the left axis, the running Net change line on the right axis, each in
  // its tile's colour (--fam-<key>). Net change can go below zero while the bars can't, so both axes are given ranges that
  // put their zero at the same height; otherwise a negative net could look positive against the bars.
  function flowOption(el) {
    var payload = JSON.parse(el.dataset.payload);
    var muted = cssVar('--ui-muted');
    var border = cssVar('--ui-border');
    var lineColor = cssVar('--fam-' + payload.line.key);
    var present = function (values) { return values.filter(function (v) { return v !== null; }); };
    var barValues = [].concat.apply([], payload.bars.map(function (b) { return present(b.values); }));
    var barMax = Math.max.apply(null, [1].concat(barValues));
    var lineValues = present(payload.line.values);
    var lineMin = Math.min.apply(null, [0].concat(lineValues));
    var lineMax = Math.max.apply(null, [0].concat(lineValues));
    if (lineMax <= 0) lineMax = Math.max(1, Math.ceil(-lineMin / 4));
    var zero = -lineMin / (lineMax - lineMin);
    var barMin = zero > 0 ? -barMax * zero / (1 - zero) : 0;
    var whole = function (v) { return Number.isInteger(v) ? v : ''; };
    var bar = function (b) {
      var color = cssVar('--fam-' + b.key);
      return { name: b.label, type: 'bar', data: b.values, barMaxWidth: 14, itemStyle: { color: color } };
    };
    return {
      animation: false,
      textStyle: { fontFamily: cssVar('--bs-body-font-family') },
      grid: { left: 44, right: 52, top: 48, bottom: 28 },
      legend: { top: 0, left: 0, textStyle: { color: cssVar('--ui-text') } },
      tooltip: {
        trigger: 'axis',
        formatter: function (params) {
          return [params[0].axisValue].concat(params.map(function (p) {
            return p.marker + p.seriesName + ': ' + (p.value === null || p.value === undefined ? '—' : p.value);
          })).join('<br>');
        },
      },
      xAxis: {
        type: 'category', data: payload.labels,
        axisLabel: { color: muted }, axisLine: { lineStyle: { color: border } },
      },
      yAxis: [
        {
          type: 'value', name: payload.barAxis, min: barMin, max: barMax, nameTextStyle: { color: muted, align: 'left' },
          axisLabel: { color: muted, formatter: function (v) { return v < 0 ? '' : whole(v); } },
          splitLine: { lineStyle: { color: border } },
        },
        {
          type: 'value', name: payload.lineAxis, min: lineMin, max: lineMax, position: 'right',
          nameTextStyle: { color: lineColor, align: 'right' },
          axisLabel: { color: lineColor, formatter: whole }, splitLine: { show: false },
        },
      ],
      series: payload.bars.map(bar).concat([{
        name: payload.line.label, type: 'line', yAxisIndex: 1, step: 'end', symbol: 'none', data: payload.line.values,
        lineStyle: { width: 2.5, color: lineColor }, itemStyle: { color: lineColor }, z: 3,
      }]),
    };
  }

  // One plain line per KPI, in its tile's family colour (--fam-<key>). The x axis is the day index; null is a gap.
  function trendOption(el) {
    var payload = JSON.parse(el.dataset.payload);
    var days = payload.days;
    var last = days.length - 1;
    var muted = cssVar('--ui-muted');
    var border = cssVar('--ui-border');
    var dayLabel = function (value) { return Number.isInteger(value) && days[value] ? days[value] : ''; };
    var line = function (l) {
      var color = cssVar('--fam-' + l.key);
      return {
        name: l.label, type: 'line', symbol: 'none', data: l.values.map(function (v, i) { return [i, v]; }),
        lineStyle: { width: 2, color: color }, itemStyle: { color: color },
      };
    };
    return {
      animation: false,
      textStyle: { fontFamily: cssVar('--bs-body-font-family') },
      grid: { left: 36, right: 16, top: 34, bottom: 28 },
      legend: { top: 0, left: 0, textStyle: { color: cssVar('--ui-text') } },
      tooltip: {
        trigger: 'axis',
        formatter: function (params) {
          return [dayLabel(params[0].value[0])].concat(params.map(function (p) {
            return p.marker + p.seriesName + ': ' + (p.value[1] === null ? '—' : p.value[1]);
          })).join('<br>');
        },
      },
      xAxis: {
        type: 'value', min: 0, max: last, minInterval: 1,
        axisLabel: { color: muted, formatter: dayLabel }, axisLine: { lineStyle: { color: border } }, splitLine: { show: false },
      },
      yAxis: { type: 'value', min: 0, minInterval: 1, axisLabel: { color: muted }, splitLine: { lineStyle: { color: border } } },
      series: payload.lines.map(line),
    };
  }

  // Enhanced navigation merges the new page into the old DOM, so an element that held a chart can be reused for other
  // content (e.g. the Activity flow chart's div becoming the Overview heatmap's wrapper). Disposing an ECharts instance
  // empties its element, so keep whatever the new page put there and restore it after the instance is released.
  function release(chart) {
    var el = chart.getDom();
    if (!el || el.hasAttribute('data-chart')) {
      chart.dispose();
      return;
    }
    var kept = Array.prototype.slice.call(el.childNodes);
    chart.dispose();
    kept.forEach(function (node) { el.appendChild(node); });
  }

  // Enhanced navigation can keep or replace chart elements, so every render starts from a clean slate.
  function renderCharts() {
    charts.forEach(release);
    charts = [];
    renderedTheme = currentTheme();
    if (!window.echarts) return;
    document.querySelectorAll('[data-chart]').forEach(function (el) {
      var existing = echarts.getInstanceByDom(el);
      if (existing) existing.dispose();
      var chart = echarts.init(el, renderedTheme === 'dark' ? 'dark' : null, { renderer: 'svg' });
      var builders = { trend: trendOption, flow: flowOption, spark: sparkOption };
      var option = (builders[el.dataset.chart] || sparkOption)(el);
      option.backgroundColor = 'transparent';
      chart.setOption(option);
      charts.push(chart);
    });
  }

  function onPage() {
    applyStoredTheme();
    bindThemeToggle();
    renderCharts();
  }

  // Re-theme the charts when the light/dark toggle flips data-theme.
  new MutationObserver(function () {
    if (renderedTheme !== null && renderedTheme !== currentTheme()) renderCharts();
  }).observe(document.documentElement, { attributes: true, attributeFilter: ['data-theme'] });

  var resizeTimer = null;
  window.addEventListener('resize', function () {
    clearTimeout(resizeTimer);
    resizeTimer = setTimeout(function () { charts.forEach(function (chart) { chart.resize(); }); }, 150);
  });

  document.addEventListener('DOMContentLoaded', function () {
    onPage();
    if (window.Blazor && Blazor.addEventListener) Blazor.addEventListener('enhancedload', onPage);
  });
})();
