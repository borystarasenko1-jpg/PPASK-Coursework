// Тренди: дані з бази даних (History/TrendData), графік Chart.js з лініями меж аварії
let chart = null;

async function load() {
    const sensor = document.getElementById('trend-sensor').value;
    const minutes = document.getElementById('trend-period').value;
    const res = await fetch(`/History/TrendData?sensor=${sensor}&minutes=${minutes}`, { cache: 'no-store' });
    if (res.redirected) { window.location.reload(); return; }
    const d = await res.json();
    const points = d.points.map(p => ({ x: new Date(p.t), y: p.v }));
    const datasets = [{
        label: d.name + (d.unit && !d.binary ? ', ' + d.unit : ''),
        data: points,
        borderColor: '#2b6cb0',
        backgroundColor: 'rgba(43,108,176,.12)',
        fill: true,
        pointRadius: 0,
        tension: 0.2,
        stepped: d.binary
    }];
    const first = points.length ? points[0].x : new Date();
    const last = points.length ? points[points.length - 1].x : new Date();
    if (d.max !== null) {
        datasets.push({ label: 'Максимум ' + d.max, data: [{ x: first, y: d.max }, { x: last, y: d.max }],
            borderColor: '#c0392b', borderDash: [6, 4], pointRadius: 0, fill: false });
    }
    if (d.min !== null) {
        datasets.push({ label: 'Мінімум ' + d.min, data: [{ x: first, y: d.min }, { x: last, y: d.min }],
            borderColor: '#d68910', borderDash: [6, 4], pointRadius: 0, fill: false });
    }
    const cfg = {
        type: 'line',
        data: { datasets },
        options: {
            animation: false,
            maintainAspectRatio: false,
            scales: {
                x: { type: 'time', time: { tooltipFormat: 'dd.MM HH:mm:ss', displayFormats: { minute: 'HH:mm', hour: 'dd.MM HH:mm', second: 'HH:mm:ss' } },
                     ticks: { maxTicksLimit: 12, maxRotation: 0 },
                     title: { display: true, text: 'Час' } },
                y: { title: { display: true, text: d.binary ? 'рух (1 — є, 0 — немає)' : d.unit } }
            },
            plugins: { legend: { position: 'top' } }
        }
    };
    if (chart) { chart.destroy(); }
    chart = new Chart(document.getElementById('trend'), cfg);
    document.getElementById('trend-info').textContent =
        `Точок: ${points.length}. Дані з бази SensorSamples (автоматичний запис кожні 2 с), оновлено ${new Date().toLocaleTimeString('uk-UA')}`;
}

document.getElementById('trend-sensor').addEventListener('change', load);
document.getElementById('trend-period').addEventListener('change', load);
setInterval(() => { if (document.getElementById('trend-auto').checked) load(); }, 5000);
load();
