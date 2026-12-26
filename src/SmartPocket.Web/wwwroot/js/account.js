document.querySelectorAll(".password-field button").forEach(button => {
    const input = document.getElementById(button.getAttribute("aria-controls"));
    const fieldName = input.labels[0].textContent.toLowerCase();
    button.setAttribute("aria-label", "Hiện " + fieldName);
    button.hidden = false;

    button.addEventListener("click", () => {
        const reveal = input.type === "password";
        input.type = reveal ? "text" : "password";
        button.textContent = reveal ? "Ẩn" : "Hiện";
        button.setAttribute("aria-label", button.textContent + " " + fieldName);
    });
});
