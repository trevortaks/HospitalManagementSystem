// Patient timeline: "Show older events" adds them below instead of opening a new page.
document.addEventListener('click', async e => {
    const link = e.target.closest('[data-load-more]');
    if (!link || link.getAttribute('aria-disabled')) return;
    e.preventDefault();
    link.setAttribute('aria-disabled', 'true');
    link.textContent = 'Loading…';
    try {
        const response = await fetch(link.href);
        if (!response.ok || response.redirected) throw new Error();
        const page = new DOMParser().parseFromString(await response.text(), 'text/html');
        const items = [...page.querySelectorAll('#timeline > li')];
        document.getElementById('timeline').append(...items);
        document.getElementById('timelineMore').replaceChildren(...page.getElementById('timelineMore').children);
        if (items[0]) { items[0].tabIndex = -1; items[0].focus(); }
    } catch {
        location.href = link.href;
    }
});
