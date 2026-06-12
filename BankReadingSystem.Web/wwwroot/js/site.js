(function () {
    const storageKey = 'bankReadingSystem.theme';
    const root = document.documentElement;

    function getPreferredTheme() {
        const storedTheme = localStorage.getItem(storageKey);
        if (storedTheme === 'light' || storedTheme === 'dark') {
            return storedTheme;
        }

        return window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
    }

    function applyTheme(theme) {
        root.setAttribute('data-bs-theme', theme);
        document.querySelectorAll('[data-theme-toggle]').forEach(function (toggle) {
            const nextTheme = theme === 'dark' ? 'light' : 'dark';
            toggle.setAttribute('aria-label', `Switch to ${nextTheme} mode`);

            const icon = toggle.querySelector('[data-theme-icon]');
            if (icon) {
                icon.textContent = theme === 'dark' ? 'Light' : 'Dark';
            }
        });

        window.dispatchEvent(new CustomEvent('bankReadingSystem:themeChanged', { detail: { theme } }));
    }

    applyTheme(getPreferredTheme());

    window.BankReadingSystemTheme = {
        current: function () {
            return root.getAttribute('data-bs-theme') || getPreferredTheme();
        },
        set: function (theme) {
            localStorage.setItem(storageKey, theme);
            applyTheme(theme);
        }
    };
})();

$(function () {
    $('[data-theme-toggle]').on('click', function () {
        const currentTheme = window.BankReadingSystemTheme.current();
        window.BankReadingSystemTheme.set(currentTheme === 'dark' ? 'light' : 'dark');
    });

    $('[data-password-toggle]').on('click', function () {
        const button = $(this);
        const input = button.closest('.input-group').find('input');
        const shouldShow = input.attr('type') === 'password';

        input.attr('type', shouldShow ? 'text' : 'password');
        button.text(shouldShow ? 'Hide' : 'Show');
        button.attr('aria-label', shouldShow ? 'Hide password' : 'Show password');
    });

    $('form').on('submit', function () {
        const form = $(this);
        if (!form.valid || form.valid()) {
            const submitButton = form.find('[type="submit"][data-loading-text]').first();
            if (submitButton.length) {
                submitButton.prop('disabled', true);
                submitButton.find('.submit-text').text(submitButton.data('loading-text'));
                submitButton.find('.spinner-border').removeClass('d-none');
            }
        }
    });

    if ($.fn.DataTable) {
        $('.datatable').DataTable({
            pageLength: 25,
            order: []
        });
    }

    if ($.fn.select2) {
        $('.select2').select2({
            theme: 'bootstrap-5',
            width: '100%'
        });
    }
});
