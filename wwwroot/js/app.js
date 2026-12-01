/* =========================================================
   PickleHub front-end script (vanilla JavaScript)

   This file runs in the browser. It shows the pages, checks
   form input, and talks to the ASP.NET Core server through
   the /api/... addresses. The server and the SQLite database
   decide what is saved; this file only displays the results.

   Login is handled by the server with a secure cookie.
   Passwords are sent to the server once and are never saved
   in the browser.
   ========================================================= */

"use strict";

const TIME_ZONE = "Asia/Manila";

/* ---------- Small helper functions ---------- */

function byId(id) {
  return document.getElementById(id);
}

function isValidEmail(email) {
  return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email);
}

// Password rule: 8–128 characters, at least one letter and one number.
function isStrongPassword(password) {
  return password.length >= 8 &&
         password.length <= 128 &&
         /[A-Za-z]/.test(password) &&
         /[0-9]/.test(password);
}

// Philippine mobile number: 09171234567, 0917 123 4567, 0917-123-4567 or +639171234567.
function isValidMobile(value) {
  const digits = value.replace(/[\s-]/g, "");
  return /^09\d{9}$/.test(digits) || /^\+?639\d{9}$/.test(digits);
}

// GCash / Maya reference number: 6–20 letters or numbers.
function isValidReference(value) {
  return /^[A-Za-z0-9]{6,20}$/.test(value);
}

// 300 -> "₱300", 1500 -> "₱1,500"
function formatPeso(amount) {
  return "₱" + Number(amount).toLocaleString("en-PH");
}

// Shows (or clears) the error message under one input field.
function setFieldError(input, message) {
  const errorElement = byId(input.id + "-error");
  if (errorElement) {
    errorElement.textContent = message;
  }
  input.classList.toggle("input-error", message !== "");
  input.setAttribute("aria-invalid", message !== "" ? "true" : "false");
}

// Shows the field errors sent back by the server: { fieldId: "message" }.
function showServerFieldErrors(errors) {
  Object.keys(errors || {}).forEach((id) => {
    const input = byId(id);
    if (input) {
      setFieldError(input, errors[id]);
    }
  });
}

// type: "success", "error", "info", or "" (plain)
function showMessage(element, text, type) {
  element.className = "alert" + (type ? " alert-" + type : "");
  element.textContent = text;
  element.hidden = false;
}

function hideMessage(element) {
  element.hidden = true;
  element.textContent = "";
}

/* ---------- Talking to the server ---------- */

// Sends a request to the server and returns { ok, status, data }.
async function api(url, options) {
  const settings = {
    method: (options && options.method) || "GET",
    headers: { "Accept": "application/json" },
    credentials: "same-origin"
  };
  if (options && options.body !== undefined) {
    settings.headers["Content-Type"] = "application/json";
    settings.body = JSON.stringify(options.body);
  }

  let response;
  try {
    response = await fetch(url, settings);
  } catch (error) {
    return {
      ok: false,
      status: 0,
      data: { message: "Cannot reach the PickleHub server. Make sure it is running (dotnet run)." }
    };
  }

  let data = {};
  try {
    data = await response.json();
  } catch (error) {
    data = {};
  }
  return { ok: response.ok, status: response.status, data: data || {} };
}

// Picks the best error message from a server reply.
function errorText(result, fallback) {
  if (result.status === 401) {
    return "Your session has ended. Please log in again.";
  }
  return (result.data && result.data.message) || fallback;
}

// If the session ended, go back to the login page. Returns true if it redirected.
function redirectIfLoggedOut(result) {
  if (result.status === 401 || result.status === 403) {
    window.location.href = "login.html";
    return true;
  }
  return false;
}

// Warns when the page was opened by double-clicking the file instead of through the server.
function warnIfOpenedAsFile() {
  if (window.location.protocol === "file:") {
    const banner = document.createElement("div");
    banner.className = "alert alert-error";
    banner.style.margin = "1rem";
    banner.textContent =
      "This page was opened as a file, so it cannot reach the server. " +
      "Run \"dotnet run\" in VS Code's terminal, then open http://localhost:5080 in your browser.";
    document.body.prepend(banner);
  }
}

/* ---------- Philippine time helpers ---------- */

// Today's date in Philippine time, as "YYYY-MM-DD".
function getManilaToday() {
  const parts = new Intl.DateTimeFormat("en-CA", {
    timeZone: TIME_ZONE,
    year: "numeric",
    month: "2-digit",
    day: "2-digit"
  }).formatToParts(new Date());
  const get = (type) => parts.find((p) => p.type === type).value;
  return get("year") + "-" + get("month") + "-" + get("day");
}

// "2026-12-01" -> "Tuesday, December 1, 2026"
function formatDate(dateText) {
  const date = new Date(dateText + "T12:00:00+08:00");
  return date.toLocaleDateString("en-US", {
    timeZone: TIME_ZONE, weekday: "long", year: "numeric", month: "long", day: "numeric"
  });
}

// "2026-12-01" -> "Dec 1, 2026"
function formatShortDate(dateText) {
  const date = new Date(dateText + "T12:00:00+08:00");
  return date.toLocaleDateString("en-US", {
    timeZone: TIME_ZONE, year: "numeric", month: "short", day: "numeric"
  });
}

/* ---------- Shared dashboard helpers ---------- */

// Asks the server who is logged in and shows their name. Returns the user, or null.
async function loadCurrentUser(expectedRole) {
  const result = await api("/api/auth/me");
  if (!result.ok || result.data.role !== expectedRole) {
    window.location.href = "login.html";
    return null;
  }
  byId("signed-in-name").textContent = result.data.fullName;
  byId("signed-in-email").textContent = result.data.email;
  return result.data;
}

// Gets the courts (with their hourly rates) and fills the given <select> boxes.
async function loadCourtOptions(selects) {
  const result = await api("/api/courts");
  if (!result.ok) {
    return [];
  }
  selects.forEach((select) => {
    result.data.forEach((court) => {
      const option = document.createElement("option");
      option.value = court.id;
      option.textContent = court.name;
      select.appendChild(option);
    });
  });
  return result.data;
}

function setUpLogout() {
  document.querySelectorAll(".logout-button").forEach((button) => {
    button.addEventListener("click", async () => {
      await api("/api/auth/logout", { method: "POST" });
      window.location.href = "index.html";
    });
  });
}

// Shows ONE section at a time (like tabs), based on the nav link clicked.
function setUpSectionNav() {
  const links = document.querySelectorAll('.main-nav a[href^="#"]');
  const sections = Array.from(links).map((link) => document.querySelector(link.getAttribute("href")));

  function showSection(id) {
    links.forEach((link) => link.classList.toggle("active", link.getAttribute("href") === "#" + id));
    sections.forEach((section) => {
      if (section) {
        section.hidden = section.id !== id;
      }
    });
    window.scrollTo(0, 0);
  }

  links.forEach((link) => {
    link.addEventListener("click", (event) => {
      event.preventDefault();
      const id = link.getAttribute("href").slice(1);
      history.replaceState(null, "", "#" + id);   // remembers the view if the page is refreshed
      showSection(id);
    });
  });

  // Open the view named in the address (for example #bookings), or the first one.
  const fromAddress = window.location.hash.slice(1);
  const isValid = sections.some((section) => section && section.id === fromAddress);
  showSection(isValid ? fromAddress : sections[0].id);
}

function openDialog(dialog) {
  if (typeof dialog.showModal === "function") {
    dialog.showModal();
  } else {
    dialog.setAttribute("open", "");
  }
}

function closeDialog(dialog) {
  if (typeof dialog.close === "function") {
    dialog.close();
  } else {
    dialog.removeAttribute("open");
  }
}

// Builds one slot card: big start time, "to end time PHT", and a status badge.
// The caller adds the action button.
function makeSlotCard(slot) {
  const card = document.createElement("div");
  card.className = "slot-card slot-" + slot.status.toLowerCase();

  const parts = slot.label.split(" – ");      // "1:00 PM – 2:00 PM" -> ["1:00 PM", "2:00 PM"]
  const time = document.createElement("div");
  time.className = "slot-time";
  time.textContent = parts[0];
  const end = document.createElement("small");
  end.textContent = "to " + parts[1] + " PHT";
  time.appendChild(end);

  const badgeWrap = document.createElement("div");
  badgeWrap.appendChild(makeBadge(slot.status));

  card.appendChild(time);
  card.appendChild(badgeWrap);
  return card;
}

function makeBadge(status) {
  const badge = document.createElement("span");
  badge.className = "badge badge-" + status.toLowerCase();
  badge.textContent = status;
  return badge;
}

function makeCell(text) {
  const td = document.createElement("td");
  td.textContent = text;
  return td;
}

// A table cell with a main line and a smaller grey line under it.
function makeCellWithSub(mainNode, subText) {
  const td = document.createElement("td");
  if (typeof mainNode === "string") {
    td.appendChild(document.createTextNode(mainNode));
  } else {
    td.appendChild(mainNode);
  }
  if (subText) {
    const sub = document.createElement("small");
    sub.className = "cell-sub";
    sub.textContent = subText;
    td.appendChild(sub);
  }
  return td;
}

// "GCash · Ref 1012345678901" or "Cash"
function paymentDetails(item) {
  return item.paymentReference ? item.paymentMethod + " · Ref " + item.paymentReference : item.paymentMethod;
}

// "By Admin: Court maintenance"
function cancellationDetails(item) {
  if (item.status !== "Cancelled" || !item.cancellationReason) {
    return "";
  }
  return "By " + (item.cancelledBy || "user") + ": " + item.cancellationReason;
}

function showEmptyRow(tbody, columns, text) {
  const tr = document.createElement("tr");
  const td = makeCell(text);
  td.colSpan = columns;
  td.className = "muted";
  tr.appendChild(td);
  tbody.appendChild(tr);
}

// Checks the cancel-reason box. Returns the reason, or null if it is not valid.
function readCancelReason() {
  const box = byId("cancelReason");
  const reason = box.value.trim();
  if (reason.length < 3) {
    setFieldError(box, "Please enter a reason for cancelling (at least 3 characters).");
    box.focus();
    return null;
  }
  setFieldError(box, "");
  return reason;
}

function resetCancelReason() {
  const box = byId("cancelReason");
  box.value = "";
  setFieldError(box, "");
}

/* =========================================================
   Registration page
   ========================================================= */
function initRegisterPage() {
  const form = byId("register-form");
  const message = byId("register-message");
  const fields = {
    fullName: byId("fullName"),
    email: byId("email"),
    contactNumber: byId("contactNumber"),
    password: byId("password"),
    confirmPassword: byId("confirmPassword")
  };
  const submitButton = form.querySelector('button[type="submit"]');

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    hideMessage(message);
    let isValid = true;

    // ----- Checks in the browser (quick feedback) -----
    if (fields.fullName.value.trim() === "") {
      setFieldError(fields.fullName, "Please enter your full name.");
      isValid = false;
    } else {
      setFieldError(fields.fullName, "");
    }

    const email = fields.email.value.trim();
    if (email === "") {
      setFieldError(fields.email, "Please enter your email address.");
      isValid = false;
    } else if (!isValidEmail(email)) {
      setFieldError(fields.email, "Please enter a valid email address (example: name@example.com).");
      isValid = false;
    } else {
      setFieldError(fields.email, "");
    }

    const contact = fields.contactNumber.value.trim();
    if (contact === "") {
      setFieldError(fields.contactNumber, "Please enter your mobile number.");
      isValid = false;
    } else if (!isValidMobile(contact)) {
      setFieldError(fields.contactNumber, "Please enter a valid Philippine mobile number (example: 09171234567).");
      isValid = false;
    } else {
      setFieldError(fields.contactNumber, "");
    }

    if (fields.password.value === "") {
      setFieldError(fields.password, "Please enter a password.");
      isValid = false;
    } else if (!isStrongPassword(fields.password.value)) {
      setFieldError(fields.password, "Password is too weak. Use 8–128 characters with at least one letter and one number.");
      isValid = false;
    } else {
      setFieldError(fields.password, "");
    }

    if (fields.confirmPassword.value === "") {
      setFieldError(fields.confirmPassword, "Please confirm your password.");
      isValid = false;
    } else if (fields.confirmPassword.value !== fields.password.value) {
      setFieldError(fields.confirmPassword, "Passwords do not match.");
      isValid = false;
    } else {
      setFieldError(fields.confirmPassword, "");
    }

    if (!isValid) {
      return;
    }

    // ----- Send to the server (it checks everything again and saves the account) -----
    submitButton.disabled = true;
    const result = await api("/api/auth/register", {
      method: "POST",
      body: {
        fullName: fields.fullName.value.trim(),
        email: email,
        contactNumber: contact,
        password: fields.password.value,
        confirmPassword: fields.confirmPassword.value
      }
    });
    submitButton.disabled = false;

    if (result.ok) {
      form.reset();
      showMessage(message, result.data.message + " Taking you to the login page…", "success");
      setTimeout(() => { window.location.href = "login.html"; }, 2000);
      return;
    }

    // Show the server's field errors (for example, "email already exists").
    showServerFieldErrors(result.data.errors);
    showMessage(message, errorText(result, "Something went wrong. Please try again."), "error");
  });
}

/* =========================================================
   Login page
   ========================================================= */
function initLoginPage() {
  const form = byId("login-form");
  const message = byId("login-message");
  const email = byId("email");
  const password = byId("password");
  const toggle = byId("toggle-password");
  const submitButton = form.querySelector('button[type="submit"]');

  toggle.addEventListener("click", () => {
    const isHidden = password.type === "password";
    password.type = isHidden ? "text" : "password";
    toggle.textContent = isHidden ? "Hide" : "Show";
    toggle.setAttribute("aria-pressed", isHidden ? "true" : "false");
    toggle.setAttribute("aria-label", isHidden ? "Hide password" : "Show password");
  });

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    hideMessage(message);
    let isValid = true;

    const emailValue = email.value.trim();
    if (emailValue === "") {
      setFieldError(email, "Please enter your email address.");
      isValid = false;
    } else if (!isValidEmail(emailValue)) {
      setFieldError(email, "Please enter a valid email address.");
      isValid = false;
    } else {
      setFieldError(email, "");
    }

    if (password.value === "") {
      setFieldError(password, "Please enter your password.");
      isValid = false;
    } else {
      setFieldError(password, "");
    }

    if (!isValid) {
      return;
    }

    submitButton.disabled = true;
    const result = await api("/api/auth/login", {
      method: "POST",
      body: { email: emailValue, password: password.value }
    });
    submitButton.disabled = false;
    password.value = "";

    if (result.ok) {
      // The server set the login cookie and tells us which dashboard to open.
      window.location.href = result.data.redirectUrl;
      return;
    }

    showMessage(message, result.data.message || "Invalid email or password.", "error");
    password.focus();
  });
}

/* =========================================================
   Player dashboard
   ========================================================= */
async function initPlayerDashboard() {
  setUpLogout();
  setUpSectionNav();

  const user = await loadCurrentUser("Player");
  if (!user) {
    return;
  }

  const form = byId("schedule-form");
  const courtSelect = byId("court-select");
  const dateInput = byId("date-select");
  const grid = byId("slot-grid");
  const heading = byId("slots-heading");
  const message = byId("player-message");
  const bookingDialog = byId("booking-dialog");
  const cancelDialog = byId("cancel-dialog");
  const bookingsBody = byId("bookings-body");
  const bookingsMessage = byId("bookings-message");
  const referenceGroup = byId("reference-group");
  const referenceInput = byId("paymentReference");

  const today = getManilaToday();
  dateInput.value = today;
  dateInput.min = today;

  let selectedSlot = null;
  let bookingToCancel = null;

  const courts = await loadCourtOptions([courtSelect]);

  function selectedCourt() {
    return courts.find((c) => String(c.id) === courtSelect.value) || { name: "", hourlyRate: 0 };
  }

  // ----- Court schedule -----
  async function renderSlots() {
    const courtId = courtSelect.value;
    const dateText = dateInput.value || today;
    const court = selectedCourt();

    heading.textContent = court.name + " — " + formatDate(dateText);
    byId("court-rate").textContent = court.name + " rate: " + formatPeso(court.hourlyRate) + " per hour.";
    grid.innerHTML = "";

    const result = await api("/api/slots?courtId=" + encodeURIComponent(courtId) + "&date=" + encodeURIComponent(dateText));
    if (redirectIfLoggedOut(result)) return;
    if (!result.ok) {
      showMessage(message, errorText(result, "Could not load the slots."), "error");
      return;
    }

    result.data.slots.forEach((slot) => {
      const card = makeSlotCard(slot);

      const button = document.createElement("button");
      button.type = "button";
      button.className = "btn btn-primary btn-small";

      if (slot.status === "Available") {
        button.textContent = "Book Slot";
        button.addEventListener("click", () => openBookingDialog(court, dateText, slot));
      } else {
        button.textContent = "Unavailable";
        button.disabled = true;
      }

      card.appendChild(button);
      grid.appendChild(card);
    });
  }

  form.addEventListener("submit", (event) => {
    event.preventDefault();
    hideMessage(message);
    if (dateInput.value && dateInput.value < today) {
      showMessage(message, "Please choose today or a future date.", "error");
      return;
    }
    renderSlots();
  });

  // ----- Booking dialog with payment method -----
  function chosenPaymentMethod() {
    return document.querySelector('input[name="paymentMethod"]:checked').value;
  }

  function updateReferenceField() {
    const needsReference = chosenPaymentMethod() !== "Cash";
    referenceGroup.hidden = !needsReference;
    if (!needsReference) {
      setFieldError(referenceInput, "");
    }
  }

  document.querySelectorAll('input[name="paymentMethod"]').forEach((radio) => {
    radio.addEventListener("change", updateReferenceField);
  });

  function openBookingDialog(court, dateText, slot) {
    selectedSlot = { courtId: court.id, date: dateText, startHour: slot.startHour };
    byId("review-court").textContent = court.name;
    byId("review-date").textContent = formatDate(dateText);
    byId("review-time").textContent = slot.label;
    byId("review-amount").textContent = formatPeso(court.hourlyRate);

    // Start fresh each time: Cash selected, empty reference.
    document.querySelector('input[name="paymentMethod"][value="Cash"]').checked = true;
    referenceInput.value = "";
    updateReferenceField();
    openDialog(bookingDialog);
  }

  byId("booking-cancel").addEventListener("click", () => closeDialog(bookingDialog));

  byId("booking-confirm").addEventListener("click", async () => {
    if (!selectedSlot) return;

    const paymentMethod = chosenPaymentMethod();
    const paymentReference = referenceInput.value.trim();
    if (paymentMethod !== "Cash" && !isValidReference(paymentReference)) {
      setFieldError(referenceInput, "Please enter the " + paymentMethod + " reference number (6–20 letters or numbers).");
      referenceInput.focus();
      return;   // keep the dialog open so the player can fix it
    }

    closeDialog(bookingDialog);
    const result = await api("/api/reservations", {
      method: "POST",
      body: {
        courtId: selectedSlot.courtId,
        date: selectedSlot.date,
        startHour: selectedSlot.startHour,
        paymentMethod: paymentMethod,
        paymentReference: paymentMethod === "Cash" ? null : paymentReference
      }
    });
    if (redirectIfLoggedOut(result)) return;

    if (result.ok) {
      const payNote = paymentMethod === "Cash"
        ? "Please pay " + formatPeso(result.data.amount) + " at the front desk before playing."
        : "The front desk will check your " + paymentMethod + " payment and mark it as Paid.";
      showMessage(
        message,
        "Reservation confirmed! Booking ID " + result.data.bookingCode + ": " +
        result.data.courtName + ", " + formatShortDate(result.data.date) + ", " + result.data.timeLabel + " PHT. " + payNote,
        "success"
      );
    } else {
      showMessage(message, errorText(result, "Could not complete the reservation."), "error");
    }
    selectedSlot = null;
    await renderSlots();
    await renderBookings();
  });

  // ----- My bookings -----
  async function renderBookings() {
    bookingsBody.innerHTML = "";
    const result = await api("/api/reservations/mine");
    if (redirectIfLoggedOut(result)) return;
    if (!result.ok) {
      showEmptyRow(bookingsBody, 7, errorText(result, "Could not load your bookings."));
      return;
    }
    if (result.data.length === 0) {
      showEmptyRow(bookingsBody, 7, "You have no bookings yet. Go to Court Schedule to make one.");
      return;
    }

    result.data.forEach((booking) => {
      const tr = document.createElement("tr");
      tr.appendChild(makeCell(booking.bookingCode));
      tr.appendChild(makeCell(booking.courtName));
      tr.appendChild(makeCellWithSub(formatShortDate(booking.date), booking.timeLabel));
      tr.appendChild(makeCell(formatPeso(booking.amount)));
      tr.appendChild(makeCellWithSub(makeBadge(booking.paymentStatus), paymentDetails(booking)));
      tr.appendChild(makeCellWithSub(makeBadge(booking.status), cancellationDetails(booking)));

      const actionTd = document.createElement("td");
      if (booking.canCancel) {
        const button = document.createElement("button");
        button.type = "button";
        button.className = "btn btn-secondary btn-small";
        button.textContent = "Cancel";
        button.addEventListener("click", () => {
          bookingToCancel = booking;
          byId("cancel-dialog-text").textContent =
            "Cancel booking " + booking.bookingCode + " on " + booking.courtName + ", " +
            formatShortDate(booking.date) + ", " + booking.timeLabel + " PHT?";
          resetCancelReason();
          openDialog(cancelDialog);
        });
        actionTd.appendChild(button);
      } else {
        actionTd.textContent = "—";
      }
      tr.appendChild(actionTd);

      bookingsBody.appendChild(tr);
    });
  }

  byId("cancel-keep").addEventListener("click", () => closeDialog(cancelDialog));

  byId("cancel-confirm").addEventListener("click", async () => {
    if (!bookingToCancel) return;
    const reason = readCancelReason();
    if (reason === null) return;   // keep the dialog open

    closeDialog(cancelDialog);
    const result = await api("/api/reservations/" + bookingToCancel.id + "/cancel", {
      method: "POST",
      body: { reason: reason }
    });
    if (redirectIfLoggedOut(result)) return;
    showMessage(
      bookingsMessage,
      result.ok ? result.data.message : errorText(result, "Could not cancel the booking."),
      result.ok ? "success" : "error"
    );
    bookingToCancel = null;
    await renderBookings();
    await renderSlots();
  });

  // ----- My profile -----
  const profileForm = byId("profile-form");
  const profileMessage = byId("profile-message");
  const profileName = byId("profileName");
  const profileContact = byId("profileContact");

  async function loadProfile() {
    const result = await api("/api/profile");
    if (redirectIfLoggedOut(result)) return;
    if (!result.ok) return;
    profileName.value = result.data.fullName;
    byId("profileEmail").value = result.data.email;
    profileContact.value = result.data.contactNumber;
    byId("profile-since").textContent = "Member since " + formatShortDate(result.data.memberSince) + ".";
  }

  profileForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    hideMessage(profileMessage);
    let isValid = true;

    if (profileName.value.trim() === "") {
      setFieldError(profileName, "Please enter your full name.");
      isValid = false;
    } else {
      setFieldError(profileName, "");
    }

    const contact = profileContact.value.trim();
    if (contact === "") {
      setFieldError(profileContact, "Please enter your mobile number.");
      isValid = false;
    } else if (!isValidMobile(contact)) {
      setFieldError(profileContact, "Please enter a valid Philippine mobile number (example: 09171234567).");
      isValid = false;
    } else {
      setFieldError(profileContact, "");
    }

    if (!isValid) return;

    const result = await api("/api/profile", {
      method: "POST",
      body: { fullName: profileName.value.trim(), contactNumber: contact }
    });
    if (redirectIfLoggedOut(result)) return;

    if (result.ok) {
      profileContact.value = result.data.contactNumber;           // shows the saved 09XXXXXXXXX format
      byId("signed-in-name").textContent = result.data.fullName;  // updates the welcome bar
      showMessage(profileMessage, result.data.message, "success");
    } else {
      showServerFieldErrors(result.data.errors);
      showMessage(profileMessage, errorText(result, "Could not save your profile."), "error");
    }
  });

  // ----- Change password -----
  const passwordForm = byId("password-form");
  const passwordMessage = byId("password-message");
  const currentPassword = byId("currentPassword");
  const newPassword = byId("newPassword");
  const confirmNewPassword = byId("confirmNewPassword");

  passwordForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    hideMessage(passwordMessage);
    let isValid = true;

    if (currentPassword.value === "") {
      setFieldError(currentPassword, "Please enter your current password.");
      isValid = false;
    } else {
      setFieldError(currentPassword, "");
    }

    if (newPassword.value === "") {
      setFieldError(newPassword, "Please enter a new password.");
      isValid = false;
    } else if (!isStrongPassword(newPassword.value)) {
      setFieldError(newPassword, "Password is too weak. Use 8–128 characters with at least one letter and one number.");
      isValid = false;
    } else {
      setFieldError(newPassword, "");
    }

    if (confirmNewPassword.value === "") {
      setFieldError(confirmNewPassword, "Please confirm your new password.");
      isValid = false;
    } else if (confirmNewPassword.value !== newPassword.value) {
      setFieldError(confirmNewPassword, "Passwords do not match.");
      isValid = false;
    } else {
      setFieldError(confirmNewPassword, "");
    }

    if (!isValid) return;

    const result = await api("/api/profile/password", {
      method: "POST",
      body: {
        currentPassword: currentPassword.value,
        newPassword: newPassword.value,
        confirmPassword: confirmNewPassword.value
      }
    });
    if (redirectIfLoggedOut(result)) return;

    if (result.ok) {
      passwordForm.reset();
      showMessage(passwordMessage, result.data.message, "success");
    } else {
      showServerFieldErrors(result.data.errors);
      showMessage(passwordMessage, errorText(result, "Could not change your password."), "error");
    }
  });

  await renderSlots();
  await renderBookings();
  await loadProfile();
}

/* =========================================================
   Administrator dashboard
   ========================================================= */
async function initAdminDashboard() {
  setUpLogout();
  setUpSectionNav();

  const user = await loadCurrentUser("Admin");
  if (!user) {
    return;
  }

  const today = getManilaToday();
  const message = byId("admin-message");

  const filterForm = byId("reservation-filter");
  const filterCourt = byId("filter-court");
  const filterDate = byId("filter-date");
  const filterPayment = byId("filter-payment");
  const tableBody = byId("reservation-body");
  const countLabel = byId("reservation-count");
  const cancelDialog = byId("cancel-dialog");
  let reservationToCancel = null;

  const manageForm = byId("manage-form");
  const manageCourt = byId("manage-court");
  const manageDate = byId("manage-date");
  const manageGrid = byId("manage-grid");
  const manageMessage = byId("manage-message");

  manageDate.value = today;
  manageDate.min = today;

  await loadCourtOptions([filterCourt, manageCourt]);

  // ----- Reservations table -----
  async function renderReservations() {
    let url = "/api/admin/reservations";
    const query = [];
    if (filterCourt.value) query.push("courtId=" + encodeURIComponent(filterCourt.value));
    if (filterDate.value) query.push("date=" + encodeURIComponent(filterDate.value));
    if (filterPayment.value) query.push("paymentStatus=" + encodeURIComponent(filterPayment.value));
    if (query.length > 0) url += "?" + query.join("&");

    tableBody.innerHTML = "";
    const result = await api(url);
    if (redirectIfLoggedOut(result)) return;
    if (!result.ok) {
      showEmptyRow(tableBody, 8, errorText(result, "Could not load reservations."));
      countLabel.textContent = "";
      return;
    }

    if (result.data.length === 0) {
      showEmptyRow(tableBody, 8, "No reservations match the selected filters.");
    }

    result.data.forEach((r) => {
      const tr = document.createElement("tr");
      tr.appendChild(makeCell(r.bookingCode));
      tr.appendChild(makeCellWithSub(r.playerName, r.playerContact));
      tr.appendChild(makeCell(r.courtName));
      tr.appendChild(makeCellWithSub(formatShortDate(r.date), r.timeLabel));
      tr.appendChild(makeCell(formatPeso(r.amount)));
      tr.appendChild(makeCellWithSub(makeBadge(r.paymentStatus), paymentDetails(r)));
      tr.appendChild(makeCellWithSub(makeBadge(r.status), cancellationDetails(r)));

      const actionTd = document.createElement("td");
      actionTd.className = "action-cell";

      if (r.canChangePayment) {
        const isPaid = r.paymentStatus === "Paid";
        const payButton = document.createElement("button");
        payButton.type = "button";
        payButton.className = "btn btn-small " + (isPaid ? "btn-secondary" : "btn-primary");
        payButton.textContent = isPaid ? "Mark Unpaid" : "Mark Paid";
        payButton.addEventListener("click", async () => {
          payButton.disabled = true;
          const action = await api("/api/admin/reservations/" + r.id + "/payment", {
            method: "POST",
            body: { status: isPaid ? "Unpaid" : "Paid" }
          });
          if (redirectIfLoggedOut(action)) return;
          showMessage(
            message,
            action.ok ? action.data.message : errorText(action, "Could not update the payment."),
            action.ok ? "success" : "error"
          );
          await renderReservations();
        });
        actionTd.appendChild(payButton);
      }

      if (r.canCancel) {
        const cancelButton = document.createElement("button");
        cancelButton.type = "button";
        cancelButton.className = "btn btn-secondary btn-small";
        cancelButton.textContent = "Cancel";
        cancelButton.addEventListener("click", () => {
          reservationToCancel = r;
          byId("cancel-dialog-text").textContent =
            "Cancel booking " + r.bookingCode + " for " + r.playerName + " on " + r.courtName + ", " +
            formatShortDate(r.date) + ", " + r.timeLabel + " PHT?";
          resetCancelReason();
          openDialog(cancelDialog);
        });
        actionTd.appendChild(cancelButton);
      }

      if (!r.canChangePayment && !r.canCancel) {
        actionTd.textContent = "—";
      }
      tr.appendChild(actionTd);

      tableBody.appendChild(tr);
    });

    countLabel.textContent = "Showing " + result.data.length + " reservation" + (result.data.length === 1 ? "" : "s") + ".";
  }

  filterForm.addEventListener("submit", (event) => {
    event.preventDefault();
    renderReservations();
  });

  byId("filter-reset").addEventListener("click", () => {
    filterCourt.value = "";
    filterDate.value = "";
    filterPayment.value = "";
    renderReservations();
  });

  byId("cancel-keep").addEventListener("click", () => closeDialog(cancelDialog));

  byId("cancel-confirm").addEventListener("click", async () => {
    if (!reservationToCancel) return;
    const reason = readCancelReason();
    if (reason === null) return;   // keep the dialog open

    closeDialog(cancelDialog);
    const result = await api("/api/admin/reservations/" + reservationToCancel.id + "/cancel", {
      method: "POST",
      body: { reason: reason }
    });
    if (redirectIfLoggedOut(result)) return;
    showMessage(
      message,
      result.ok ? result.data.message : errorText(result, "Could not cancel the reservation."),
      result.ok ? "success" : "error"
    );
    reservationToCancel = null;
    await renderReservations();
    await renderManageSlots();
  });

  // ----- Manage slots -----
  async function renderManageSlots() {
    const courtId = manageCourt.value;
    const dateText = manageDate.value || today;
    manageGrid.innerHTML = "";

    const result = await api("/api/admin/slots?courtId=" + encodeURIComponent(courtId) + "&date=" + encodeURIComponent(dateText));
    if (redirectIfLoggedOut(result)) return;
    if (!result.ok) {
      showMessage(manageMessage, errorText(result, "Could not load the slots."), "error");
      return;
    }

    result.data.slots.forEach((slot) => {
      const card = makeSlotCard(slot);

      const button = document.createElement("button");
      button.type = "button";
      button.className = "btn btn-small";

      if (slot.status === "Available" || slot.status === "Blocked") {
        const isBlock = slot.status === "Available";
        button.textContent = isBlock ? "Block" : "Unblock";
        button.classList.add(isBlock ? "btn-danger" : "btn-primary");
        button.addEventListener("click", async () => {
          button.disabled = true;
          const action = await api("/api/admin/slots/" + (isBlock ? "block" : "unblock"), {
            method: "POST",
            body: { courtId: Number(courtId), date: dateText, startHour: slot.startHour }
          });
          if (redirectIfLoggedOut(action)) return;
          showMessage(
            manageMessage,
            action.ok ? action.data.message : errorText(action, "Could not update the slot."),
            action.ok ? "success" : "error"
          );
          await renderManageSlots();
        });
      } else {
        button.textContent = slot.status;
        button.disabled = true;
        button.title = slot.status === "Reserved"
          ? "Cancel the reservation before blocking this slot."
          : "Past slots cannot be changed.";
      }

      card.appendChild(button);
      manageGrid.appendChild(card);
    });
  }

  manageForm.addEventListener("submit", (event) => {
    event.preventDefault();
    hideMessage(manageMessage);
    renderManageSlots();
  });

  // ----- Courts and rates -----
  const courtsBody = byId("courts-body");
  const courtsMessage = byId("courts-message");

  async function renderCourts() {
    courtsBody.innerHTML = "";
    const result = await api("/api/courts");
    if (redirectIfLoggedOut(result)) return;
    if (!result.ok) {
      showEmptyRow(courtsBody, 3, errorText(result, "Could not load courts."));
      return;
    }

    result.data.forEach((court) => {
      const tr = document.createElement("tr");
      tr.appendChild(makeCell(court.name));

      const rateTd = document.createElement("td");
      const rateInput = document.createElement("input");
      rateInput.type = "number";
      rateInput.min = "0";
      rateInput.max = "100000";
      rateInput.step = "10";
      rateInput.value = court.hourlyRate;
      rateInput.className = "rate-input";
      rateInput.setAttribute("aria-label", "Rate per hour for " + court.name);
      rateTd.appendChild(rateInput);
      tr.appendChild(rateTd);

      const actionTd = document.createElement("td");
      const saveButton = document.createElement("button");
      saveButton.type = "button";
      saveButton.className = "btn btn-primary btn-small";
      saveButton.textContent = "Save Rate";
      saveButton.addEventListener("click", async () => {
        const rate = Number(rateInput.value);
        if (rateInput.value === "" || !Number.isInteger(rate) || rate < 0 || rate > 100000) {
          showMessage(courtsMessage, "Please enter a whole-peso rate from ₱0 to ₱100,000.", "error");
          return;
        }
        const action = await api("/api/admin/courts/" + court.id + "/rate", {
          method: "POST",
          body: { hourlyRate: rate }
        });
        if (redirectIfLoggedOut(action)) return;
        showMessage(
          courtsMessage,
          action.ok ? action.data.message : errorText(action, "Could not save the rate."),
          action.ok ? "success" : "error"
        );
        await renderCourts();
      });
      actionTd.appendChild(saveButton);
      tr.appendChild(actionTd);

      courtsBody.appendChild(tr);
    });
  }

  // ----- Reports -----
  const reportForm = byId("report-form");
  const reportFrom = byId("report-from");
  const reportTo = byId("report-to");
  const reportMessage = byId("report-message");

  // Default range: the current month.
  const year = Number(today.slice(0, 4));
  const month = Number(today.slice(5, 7));
  const lastDay = new Date(Date.UTC(year, month, 0)).getUTCDate();
  reportFrom.value = today.slice(0, 8) + "01";
  reportTo.value = today.slice(0, 8) + String(lastDay).padStart(2, "0");

  async function renderReport() {
    hideMessage(reportMessage);
    if (!reportFrom.value || !reportTo.value) {
      showMessage(reportMessage, "Please choose both a From and a To date.", "error");
      return;
    }

    const result = await api("/api/admin/report?from=" + encodeURIComponent(reportFrom.value) + "&to=" + encodeURIComponent(reportTo.value));
    if (redirectIfLoggedOut(result)) return;
    if (!result.ok) {
      showMessage(reportMessage, errorText(result, "Could not load the report."), "error");
      return;
    }

    const data = result.data;
    byId("stat-confirmed").textContent = data.summary.confirmedBookings;
    byId("stat-cancelled").textContent = data.summary.cancelledBookings;
    byId("stat-collected").textContent = formatPeso(data.summary.amountCollected);
    byId("stat-unpaid").textContent = formatPeso(data.summary.amountUnpaid);

    const courtBody = byId("report-court-body");
    courtBody.innerHTML = "";
    data.byCourt.forEach((row) => {
      const tr = document.createElement("tr");
      tr.appendChild(makeCellWithSub(row.courtName, formatPeso(row.hourlyRate) + " / hour"));
      tr.appendChild(makeCell(row.confirmedBookings));
      tr.appendChild(makeCell(row.cancelledBookings));
      tr.appendChild(makeCell(formatPeso(row.amountCollected)));
      tr.appendChild(makeCell(formatPeso(row.amountUnpaid)));
      courtBody.appendChild(tr);
    });

    const methodBody = byId("report-method-body");
    methodBody.innerHTML = "";
    data.byPaymentMethod.forEach((row) => {
      const tr = document.createElement("tr");
      tr.appendChild(makeCell(row.paymentMethod));
      tr.appendChild(makeCell(row.bookings));
      tr.appendChild(makeCell(formatPeso(row.amountCollected)));
      methodBody.appendChild(tr);
    });

    byId("report-busiest").textContent = data.busiestHours.length === 0
      ? "No confirmed bookings in this period."
      : data.busiestHours.map((h) => h.timeLabel + " (" + h.bookings + ")").join(", ");
  }

  reportForm.addEventListener("submit", (event) => {
    event.preventDefault();
    renderReport();
  });

  await renderReservations();
  await renderManageSlots();
  await renderCourts();
  await renderReport();
}

/* =========================================================
   Start the right code for the current page
   ========================================================= */
document.addEventListener("DOMContentLoaded", () => {
  warnIfOpenedAsFile();

  if (byId("register-form")) {
    initRegisterPage();
  }
  if (byId("login-form")) {
    initLoginPage();
  }
  if (document.body.dataset.page === "player") {
    initPlayerDashboard();
  }
  if (document.body.dataset.page === "admin") {
    initAdminDashboard();
  }
});