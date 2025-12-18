// Simple animation helpers
document.addEventListener('DOMContentLoaded', () => {
  document.querySelectorAll('.animate-fade').forEach(el => {
    el.style.opacity = '0';
    el.style.transform = 'translateY(8px)';
    requestAnimationFrame(() => {
      el.style.transition = 'opacity .6s ease, transform .6s ease';
      el.style.opacity = '1';
      el.style.transform = 'translateY(0)';
    });
  });

  document.querySelectorAll('.animate-rise').forEach((el, i) => {
    el.style.opacity = '0';
    el.style.transform = 'translateY(14px)';
    setTimeout(() => {
      el.style.transition = 'opacity .6s ease, transform .6s ease';
      el.style.opacity = '1';
      el.style.transform = 'translateY(0)';
    }, 120 + i * 80);
  });
});
