// Schedules/Edit: add, remove and copy the lines of a day.
const week = document.getElementById('weekForm');
let added = 0;

const addLine = day => {
    const html = day.querySelector('template').innerHTML.replaceAll('NEW', `new${added++}`);
    day.querySelector('[data-periods]').insertAdjacentHTML('beforeend', html);
    return day.querySelector('[data-periods]').lastElementChild;
};
const fields = line => [...line.querySelectorAll('select, input[type="time"]')];

week.addEventListener('click', e => {
    if (e.target.closest('[data-add-period]')) {
        fields(addLine(e.target.closest('[data-day]')))[1].focus();
    } else if (e.target.closest('[data-remove-period]')) {
        const day = e.target.closest('[data-day]');
        e.target.closest('[data-period]').remove();
        day.querySelector('[data-add-period]').focus();
    } else if (e.target.closest('[data-copy-monday]')) {
        const monday = [...week.querySelectorAll('[data-day="Monday"] [data-period]')];
        ['Tuesday', 'Wednesday', 'Thursday', 'Friday'].forEach(name => {
            const day = week.querySelector(`[data-day="${name}"]`);
            day.querySelector('[data-periods]').replaceChildren();
            monday.forEach(line => {
                const values = fields(line).map(f => f.value);
                fields(addLine(day)).forEach((f, i) => { f.value = values[i]; });
            });
        });
    }
});
