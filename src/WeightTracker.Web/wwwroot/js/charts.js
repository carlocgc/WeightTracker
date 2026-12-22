// Draws one series. Values are already in the display unit; null leaves a gap.
function createSeriesChart(canvasId, type, labels, values, unit, { signed = false, details = null } = {}) {
  const canvas = document.getElementById(canvasId);
  if (!canvas || !window.Chart) {
    return null;
  }

  const format = (value) => `${signed && value > 0 ? '+' : ''}${Number(value.toFixed(2))} ${unit}`;

  return new Chart(canvas, {
    type,
    data: {
      labels,
      datasets: [{
        data: values,
        borderColor: '#28f0d4',
        backgroundColor: type === 'bar' ? '#12c9b2' : '#28f0d4',
        borderWidth: type === 'bar' ? 0 : 2,
        borderRadius: 4,
        maxBarThickness: 36,
        pointRadius: values.length > 30 ? 0 : 4,
        tension: 0.2,
      }],
    },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      interaction: { mode: 'index', intersect: false },
      plugins: {
        legend: { display: false },
        tooltip: {
          displayColors: false,
          callbacks: {
            label: (item) => format(item.parsed.y),
            afterLabel: (item) => (details ? details[item.dataIndex] : ''),
          },
        },
      },
      scales: {
        x: { grid: { display: false }, ticks: { color: '#8d98aa', maxTicksLimit: 8, maxRotation: 0 } },
        y: {
          grid: { color: (context) => (signed && context.tick.value === 0 ? 'rgba(255,255,255,0.35)' : 'rgba(255,255,255,0.06)') },
          ticks: { color: '#8d98aa', maxTicksLimit: 6, callback: format },
        },
      },
    },
  });
}
