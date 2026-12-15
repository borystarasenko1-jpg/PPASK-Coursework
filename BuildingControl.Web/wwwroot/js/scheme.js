// Мнемосхема: оновлення показань, станів механізмів і аварій без перезавантаження сторінки,
// надсилання команд керування (fetch POST з анти-підробним токеном)
const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value;
const states = {};

function fmtTime(iso) {
    return new Date(iso).toLocaleTimeString('uk-UA');
}

function formatValue(value, unit) {
    if (typeof value === 'boolean') {
        return value ? 'рух є' : 'руху немає';
    }
    if (typeof value === 'number') {
        const digits = unit === 'ppm' || unit === '%' ? 0 : 1;
        return value.toFixed(digits) + ' ' + unit;
    }
    return String(value) + ' ' + unit;
}

async function getJson(url) {
    const res = await fetch(url, { cache: 'no-store' });
    if (res.redirected) {
        window.location.reload();
        throw new Error('session expired');
    }
    if (!res.ok) {
        throw new Error('HTTP ' + res.status);
    }
    return res.json();
}

function showReading(r) {
    const box = document.querySelector(`.sensor[data-topic="${r.topic}"]`);
    if (!box) return;
    box.querySelector('.value').textContent = formatValue(r.value, box.dataset.unit || '');
    box.querySelector('.time').textContent = 'виміряно ' + fmtTime(r.measuredAtUtc);
    // Стан визначає сервер (AlarmMonitor): Normal, High або Low
    box.classList.toggle('alarm', r.state !== 'Normal');
    box.classList.toggle('alarm-low', r.state === 'Low');
    box.classList.add('fresh');
    setTimeout(() => box.classList.remove('fresh'), 600);
}

async function refresh() {
    const status = document.getElementById('scheme-status');
    try {
        const list = await getJson('/Scheme/Current');
        list.forEach(showReading);
        status.textContent = list.length === 0
            ? 'Сервер ще не отримав жодного повідомлення MQTT'
            : 'Останнє оновлення: ' + new Date().toLocaleTimeString('uk-UA') + ' (датчиків: ' + list.length + ')';
    } catch (e) {
        status.textContent = 'Помилка зв\'язку з сервером';
    }
}

function showActuator(a) {
    states[a.topic] = a;
    document.querySelectorAll(`.actuator[data-topic="${a.topic}"]`).forEach(el => {
        el.classList.toggle('on', a.isOn);
        el.classList.toggle('off', !a.isOn);
        el.classList.toggle('manual', a.mode === 'Manual');
        el.querySelector('.state').textContent = a.isOn ? 'УВІМК' : 'ВИМК';
        el.querySelector('.mode').textContent = a.mode === 'Manual' ? 'режим: РУЧНИЙ' : 'режим: авто';
        el.title = a.reason;
    });
    const card = document.querySelector(`.control-card[data-topic="${a.topic}"]`);
    if (!card) return;
    const badge = card.querySelector('.state-badge');
    badge.textContent = (a.isOn ? 'УВІМК' : 'ВИМК') + ' · ' + (a.mode === 'Manual' ? 'ручний' : 'авто');
    badge.className = 'badge state-badge ' + (a.isOn ? 'bg-success' : 'bg-secondary');
    card.querySelector('.reason').textContent = 'причина: ' + a.reason + ' · ' + fmtTime(a.changedAtUtc);
    card.querySelectorAll('.cmd[data-cmd="auto"]').forEach(b => b.classList.toggle('active', a.mode === 'Auto'));
    card.querySelectorAll('.cmd[data-cmd="manual"]').forEach(b => b.classList.toggle('active', a.mode === 'Manual'));
    const canControl = !card.querySelector('.cmd[data-cmd="auto"]').disabled;
    card.querySelectorAll('.manual-only').forEach(b => b.disabled = !canControl || a.mode !== 'Manual');
    const form = card.querySelector('form.setpoints');
    if (form && a.supportsSetpoints && document.activeElement?.form !== form) {
        form.onLevel.placeholder = form.onLevel.value || a.onLevel;
        form.offLevel.placeholder = form.offLevel.value || a.offLevel;
        if (!form.dataset.touched) {
            form.onLevel.value = a.onLevel;
            form.offLevel.value = a.offLevel;
        }
    }
}

async function refreshActuators() {
    try {
        (await getJson('/Scheme/Actuators')).forEach(showActuator);
    } catch (e) {
        console.error('Помилка оновлення механізмів', e);
    }
}

async function refreshAlarms() {
    try {
        const list = await getJson('/Scheme/Alarms');
        const ul = document.getElementById('alarm-list');
        ul.innerHTML = '';
        if (list.length === 0) {
            ul.innerHTML = '<li class="list-group-item text-success">Аварій немає</li>';
            return;
        }
        list.forEach(a => {
            const li = document.createElement('li');
            li.className = 'list-group-item list-group-item-danger';
            const what = a.state === 'High' ? 'вище макс. ' + a.max : 'нижче мін. ' + a.min;
            li.textContent = `${a.sensorName}: ${a.value.toFixed(1)} ${a.unit} (${what}) з ${fmtTime(a.sinceUtc)}`;
            ul.appendChild(li);
        });
    } catch (e) {
        console.error(e);
    }
}

const scenarioNames = { Normal: 'нормальна робота', Overheat: 'перегрів', Cold: 'переохолодження', HighHumidity: 'висока вологість', HighCo2: 'високий CO₂', Unknown: 'невідомо' };

async function refreshStatus() {
    try {
        const s = await getJson('/Scheme/Status');
        const link = document.getElementById('link-status');
        if (!s.brokerConnected) {
            link.className = 'badge bg-danger'; link.textContent = 'MQTT-брокер недоступний';
        } else if (!s.simulatorOnline) {
            link.className = 'badge bg-warning text-dark'; link.textContent = 'немає даних від об\'єкта';
        } else {
            link.className = 'badge bg-success'; link.textContent = 'зв\'язок з об\'єктом: норма';
        }
        const sc = document.getElementById('scenario-badge');
        sc.textContent = 'сценарій: ' + (scenarioNames[s.scenario] || s.scenario);
        sc.className = 'badge ' + (s.scenario === 'Normal' ? 'bg-info text-dark' : 'bg-danger');
    } catch (e) { /* відобразиться в scheme-status */ }
}

async function post(url, data) {
    const body = new URLSearchParams(data);
    body.append('__RequestVerificationToken', token);
    const res = await fetch(url, { method: 'POST', body });
    if (res.status === 403 || res.redirected) {
        return { ok: false, message: 'Недостатньо прав для цієї дії' };
    }
    return res.json();
}

// Після підтвердження симулятором показуємо результат виконання
async function waitAck(id, target) {
    for (let i = 0; i < 10 && id; i++) {
        await new Promise(r => setTimeout(r, 500));
        const s = await getJson('/Control/CommandStatus?id=' + id).catch(() => null);
        if (s && s.status !== 'Sent') {
            target.className = 'small mt-2 result ' + (s.status === 'Done' ? 'text-success' : 'text-danger');
            target.textContent = (s.status === 'Done' ? '✔ ' : '✖ ') + s.message;
            refreshActuators();
            return;
        }
    }
    target.className = 'small mt-2 result text-warning';
    target.textContent = 'Немає підтвердження від об\'єкта (симулятор не відповідає)';
}

async function sendCommand(card, data) {
    const result = card.querySelector('.result');
    result.className = 'small mt-2 result text-muted';
    result.textContent = 'Надсилання…';
    try {
        const r = await post('/Control/Actuator', data);
        if (!r.ok) {
            result.className = 'small mt-2 result text-danger';
            result.textContent = '✖ ' + r.message;
            return false;
        }
        result.textContent = r.message + ', очікування підтвердження…';
        await waitAck(r.commandId, result);
        return true;
    } catch (e) {
        result.className = 'small mt-2 result text-danger';
        result.textContent = 'Помилка обміну з сервером';
        return false;
    }
}

document.querySelectorAll('.control-card').forEach(card => {
    const key = card.dataset.key;
    card.querySelectorAll('.cmd').forEach(btn =>
        btn.addEventListener('click', () => sendCommand(card, { key, command: btn.dataset.cmd })));
    const form = card.querySelector('form.setpoints');
    if (form) {
        form.addEventListener('input', () => form.dataset.touched = '1');
        form.addEventListener('submit', async ev => {
            ev.preventDefault();
            // Відхилені значення лишаються у полях, щоб користувач міг їх виправити
            const accepted = await sendCommand(card, { key, command: 'setpoints', onLevel: form.onLevel.value, offLevel: form.offLevel.value });
            if (accepted) delete form.dataset.touched;
        });
    }
});

document.querySelectorAll('.scenario').forEach(btn => btn.addEventListener('click', async () => {
    const out = document.getElementById('scenario-result');
    const r = await post('/Control/Scenario', { scenario: btn.dataset.scenario });
    out.className = 'small mt-1 ' + (r.ok ? 'text-success' : 'text-danger');
    out.textContent = r.message;
    if (r.ok) {
        const fake = document.createElement('div');
        await waitAck(r.commandId, fake);
        out.className = fake.className.replace('result', '');
        out.textContent = fake.textContent;
        refreshStatus();
    }
}));

refresh();
refreshActuators();
refreshAlarms();
refreshStatus();
setInterval(refresh, 2000);
setInterval(refreshActuators, 1000);
setInterval(refreshAlarms, 2000);
setInterval(refreshStatus, 3000);
