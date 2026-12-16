(() => {
  const copyButton = document.querySelector(".copy-btn");
  const copyStatus = document.getElementById("copy-status");
  const hash = copyButton?.dataset.copy || "";

  if (!copyButton || !hash) {
    return;
  }

  let resetTimer;

  const showStatus = (message) => {
    if (copyStatus) {
      copyStatus.textContent = message;
    }

    window.clearTimeout(resetTimer);
    resetTimer = window.setTimeout(() => {
      copyButton.textContent = "Скопировать";
      if (copyStatus) {
        copyStatus.textContent = "";
      }
    }, 2200);
  };

  const copyWithFallback = () => {
    const textarea = document.createElement("textarea");
    textarea.value = hash;
    textarea.setAttribute("readonly", "");
    textarea.style.position = "fixed";
    textarea.style.opacity = "0";
    textarea.style.pointerEvents = "none";
    document.body.appendChild(textarea);
    textarea.select();

    let copied = false;
    try {
      copied = document.execCommand("copy");
    } catch {
      copied = false;
    }

    document.body.removeChild(textarea);
    return copied;
  };

  copyButton.addEventListener("click", async () => {
    let copied = false;

    try {
      if (navigator.clipboard && window.isSecureContext) {
        await navigator.clipboard.writeText(hash);
        copied = true;
      } else {
        copied = copyWithFallback();
      }
    } catch {
      copied = copyWithFallback();
    }

    if (copied) {
      copyButton.textContent = "Скопировано";
      showStatus("Хеш скопирован в буфер обмена.");
    } else {
      showStatus("Не удалось скопировать. Выделите хеш вручную.");
    }
  });
})();
