const header = document.querySelector('.site-header');
const toggle = header.querySelector('.nav-toggle');
const navigation = header.querySelector('nav');
const compact = window.matchMedia('(max-width: 1239px)');

function setExpanded(expanded) {
    toggle.setAttribute('aria-expanded', String(expanded));
    navigation.hidden = compact.matches && !expanded;
}

toggle.addEventListener('click', () => {
    setExpanded(toggle.getAttribute('aria-expanded') !== 'true');
});

header.addEventListener('keydown', event => {
    if (event.key === 'Escape' && toggle.getAttribute('aria-expanded') === 'true') {
        setExpanded(false);
        toggle.focus();
    }
});

document.addEventListener('click', event => {
    if (!header.contains(event.target)) {
        setExpanded(false);
    }
});

header.addEventListener('focusout', event => {
    if (event.relatedTarget && !header.contains(event.relatedTarget)) {
        setExpanded(false);
    }
});

compact.addEventListener('change', () => {
    const hadFocus = navigation.contains(document.activeElement);
    setExpanded(false);
    if (compact.matches && hadFocus) {
        toggle.focus();
    }
});

header.classList.add('nav-ready');
setExpanded(false);
