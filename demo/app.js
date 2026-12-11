const PASSWORD = "ServiceDesk!Demo1";
const STORAGE_KEY = "servicedesk.demo.v1";
const SESSION_KEY = "servicedesk.demo.user";

const users = [
  { id: "jordan", username: "jordan.lee", name: "Jordan Lee", role: "Employee", department: "End-User Computing" },
  { id: "sam", username: "sam.patel", name: "Sam Patel", role: "Agent", department: "Service Desk" },
  { id: "riley", username: "riley.morgan", name: "Riley Morgan", role: "Administrator", department: "IT Operations" }
];

const exercises = [
  { id: "iis", title: "IIS app pool failure", component: "IIS portal", down: "Unhealthy", command: "Stop-WebAppPool ServiceDeskPool", fix: "Start-WebAppPool ServiceDeskPool, then request /health/live." },
  { id: "worker", title: "Windows Service failure", component: "Windows Service", down: "Unhealthy", command: "Stop-Service ServiceDeskWorker", fix: "Start-Service ServiceDeskWorker and confirm a new heartbeat." },
  { id: "api", title: "OpenShift rollout failure", component: "OpenShift API", down: "Unhealthy", command: "oc rollout status deployment/servicedesk-api", fix: "oc rollout undo deployment/servicedesk-api" },
  { id: "selector", title: "Service has no endpoints", component: "OpenShift API", down: "Unreachable", command: "oc get endpoints servicedesk-api", fix: "Match the Service selector to the pod label app=servicedesk-api." },
  { id: "sql-auth", title: "SQL authentication failure", component: "Database", down: "Unhealthy", command: "Test-SqlConnectivity.ps1", fix: "Restore the runtime login and the OpenShift secret, then restart the API pods." },
  { id: "sql-timeout", title: "SQL connection timeout", component: "Database", down: "Unreachable", command: "Test-NetConnection host -Port 1433", fix: "Check the private route, security group, and SQL TCP 1433. Do not open 1433 publicly." },
  { id: "drift", title: "Terraform drift", component: null, down: null, command: "terraform plan -detailed-exitcode", fix: "Review the plan and apply only after cost approval, or revert the console change." },
  { id: "cicd", title: "Failed deployment", component: null, down: null, command: "gh run view --log-failed", fix: "Redeploy the previous image or rerun the last successful workflow." }
];

let componentState = {
  "IIS portal": "Healthy",
  "Windows Service": "Healthy",
  "OpenShift API": "Healthy",
  "Database": "Healthy"
};
let activeExercise = null;
let message = "";
let error = "";

function escapeHtml(value) {
  return String(value ?? "").replace(/[&<>"']/g, (character) => ({
    "&": "&amp;",
    "<": "&lt;",
    ">": "&gt;",
    '"': "&quot;",
    "'": "&#39;"
  }[character]));
}

function loadState() {
  const saved = localStorage.getItem(STORAGE_KEY);
  if (!saved) {
    const state = { nextNumber: 1060, tickets: seedTickets() };
    localStorage.setItem(STORAGE_KEY, JSON.stringify(state));
    return state;
  }
  return JSON.parse(saved);
}

function saveState(state) {
  localStorage.setItem(STORAGE_KEY, JSON.stringify(state));
}

function seedTickets() {
  const now = Date.now();
  const hour = 60 * 60 * 1000;
  const day = 24 * hour;
  function ticket(number, title, description, priority, status, category, requesterId, assigneeId, age, comments) {
    const created = now - age;
    const dueHours = { Critical: 4, High: 8, Medium: 24, Low: 72 }[priority];
    return {
      id: crypto.randomUUID(),
      number,
      title,
      description,
      priority,
      status,
      category,
      requesterId,
      assigneeId,
      created,
      updated: created + hour,
      due: created + dueHours * hour,
      resolved: status === "Resolved" || status === "Closed" ? created + 2 * hour : null,
      closed: status === "Closed" ? created + 3 * hour : null,
      comments,
      history: [{ action: "Created", actorId: requesterId, detail: status, at: created }]
    };
  }
  return [
    ticket(1042, "VPN client fails after laptop refresh", "The VPN client closes during sign-in after the monthly laptop refresh.", "High", "InProgress", "Network", "jordan", "sam", 6 * hour, [{ authorId: "sam", body: "Reproduced on the rebuilt image.", internal: false, at: now - 4 * hour }]),
    ticket(1051, "Payroll portal timing out for finance", "The payroll portal returns a gateway timeout during the finance close.", "Critical", "InProgress", "Software", "jordan", "sam", 6 * hour, []),
    ticket(1044, "Print queue stuck in the west wing", "Jobs sent to the west wing copier stay in the queue.", "Medium", "Open", "Hardware", "jordan", null, 30 * hour, []),
    ticket(1055, "New hire laptop for the design pod", "A design hire starts Monday and needs a standard laptop and dock.", "Medium", "Open", "Hardware", "sam", null, 3 * hour, []),
    ticket(1018, "Vendor portal access for a new buyer", "Procurement approved a vendor portal account for a new buyer.", "Low", "Resolved", "Access", "jordan", "sam", 5 * day, [])
  ];
}

function currentUser() {
  const id = sessionStorage.getItem(SESSION_KEY);
  return users.find((user) => user.id === id) || null;
}

function userName(id) {
  return users.find((user) => user.id === id)?.name || "Unassigned";
}

function isOverdue(ticket) {
  return ticket.due < Date.now() && ticket.status !== "Resolved" && ticket.status !== "Closed";
}

function visibleTickets(state, user) {
  if (user.role === "Employee") {
    return state.tickets.filter((ticket) => ticket.requesterId === user.id);
  }
  return state.tickets;
}

function formatWhen(value) {
  return new Date(value).toISOString().slice(0, 16).replace("T", " ") + " UTC";
}

function statusLabel(status) {
  return status === "InProgress" ? "In Progress" : status;
}

function render() {
  const user = currentUser();
  const route = location.hash || "#/";
  document.body.className = user ? "" : "auth-body";
  document.getElementById("app").innerHTML = user ? shell(user, route) : loginView();
}

function loginView() {
  return `<main class="auth-shell"><section class="auth-card">
    <div class="brand"><span class="brand-mark">SD</span><div><strong>ServiceDesk</strong><small>Portfolio demonstration</small></div></div>
    <h1>Sign in</h1>
    <p class="lede">This page stores tickets in your browser. It does not contact AWS, OpenShift, or SQL Server.</p>
    ${error ? `<div class="banner error" role="alert">${escapeHtml(error)}</div>` : ""}
    <form id="login-form" class="stack">
      <label>Username <input name="username" autocomplete="username" required /></label>
      <label>Password <input name="password" type="password" autocomplete="current-password" required /></label>
      <button class="button" type="submit">Sign in</button>
    </form>
    <div class="hint"><p><strong>Demonstration accounts</strong></p>
      <p>jordan.lee is an employee, sam.patel is an agent, and riley.morgan is an administrator. Password <code>${PASSWORD}</code>.</p></div>
  </section></main>`;
}

function shell(user, route) {
  const path = route.split("?")[0];
  const agent = user.role !== "Employee";
  let page;
  if (path.startsWith("#/tickets/") && path !== "#/tickets/new") {
    page = detailView(user, path.split("/")[2]);
  } else if (path === "#/tickets/new") {
    page = createView();
  } else if (path === "#/tickets") {
    page = listView(user);
  } else if (path === "#/health") {
    page = agent
      ? healthView()
      : { title: "Access denied", html: `<section class="card"><p>Infrastructure is available to agents and administrators.</p></section>` };
  } else {
    page = dashboardView(user);
  }
  return `<div class="shell">
    <aside class="sidebar">
      <div class="brand"><span class="brand-mark">SD</span><div><strong>ServiceDesk</strong><small>Helios Industrial</small></div></div>
      <nav class="side-nav">
        <a class="${path === "#/" ? "active" : ""}" href="#/">Dashboard</a>
        <a class="${path === "#/tickets" ? "active" : ""}" href="#/tickets">Tickets</a>
        <a class="${path === "#/tickets/new" ? "active" : ""}" href="#/tickets/new">New ticket</a>
        ${agent ? `<a class="${path === "#/health" ? "active" : ""}" href="#/health">Infrastructure</a>` : ""}
      </nav>
      <div class="sidebar-foot"><div><strong>${escapeHtml(user.name)}</strong><small>${escapeHtml(user.role)}</small></div>
        <button class="text-button" id="sign-out" type="button">Sign out</button></div>
    </aside>
    <div class="workspace">
      <header class="topbar"><div><p class="eyebrow">Browser demonstration</p><h1>${page.title}</h1></div>
        <button class="text-button dark" id="sign-out-top" type="button">Sign out</button></header>
      <section class="content">
        <div class="sim-banner"><strong>Demonstration data stored in this browser.</strong>Infrastructure readings on the health page are simulated. Destroying AWS infrastructure does not remove this page.</div>
        ${message ? `<div class="banner success" role="status">${escapeHtml(message)}</div>` : ""}
        ${error ? `<div class="banner error" role="alert">${escapeHtml(error)}</div>` : ""}
        ${page.html}
      </section>
    </div>
  </div>`;
}

function dashboardView(user) {
  const state = loadState();
  const tickets = visibleTickets(state, user);
  const count = (status) => tickets.filter((ticket) => ticket.status === status).length;
  const overdue = tickets.filter(isOverdue).length;
  const recent = [...tickets].sort((a, b) => b.updated - a.updated).slice(0, 5);
  return {
    title: user.role === "Employee" ? "My work" : "Service queue",
    html: `<div class="metric-grid">
      <article class="metric"><span>Open</span><strong>${count("Open")}</strong></article>
      <article class="metric"><span>In progress</span><strong>${count("InProgress")}</strong></article>
      <article class="metric"><span>Overdue</span><strong>${overdue}</strong></article>
      <article class="metric"><span>Resolved</span><strong>${count("Resolved")}</strong></article>
    </div>
    <section class="card"><header class="card-head"><h2>Recent tickets</h2><a href="#/tickets">View all</a></header>
      <ul class="ticket-list">${recent.map(ticketRow).join("") || `<li class="empty">No tickets yet.</li>`}</ul>
    </section>`
  };
}

function ticketRow(ticket) {
  return `<li><a href="#/tickets/${ticket.id}"><span class="ticket-id">SD-${ticket.number}</span><span class="ticket-title">${escapeHtml(ticket.title)}</span></a>
    <span class="badge ${ticket.priority.toLowerCase()}">${ticket.priority}</span>
    <span class="badge status">${statusLabel(ticket.status)}</span>
    ${isOverdue(ticket) ? `<span class="badge overdue">Overdue</span>` : ""}</li>`;
}

function listView(user) {
  const state = loadState();
  const params = new URLSearchParams(location.hash.split("?")[1] || "");
  const query = (params.get("q") || "").toLowerCase();
  const status = params.get("status") || "";
  let tickets = visibleTickets(state, user);
  if (query) {
    tickets = tickets.filter((ticket) => ticket.title.toLowerCase().includes(query) || `sd-${ticket.number}`.includes(query));
  }
  if (status) {
    tickets = tickets.filter((ticket) => ticket.status === status);
  }
  const options = ["", "Open", "InProgress", "Pending", "Resolved", "Closed"].map((value) =>
    `<option value="${value}" ${value === status ? "selected" : ""}>${value ? statusLabel(value) : "Any status"}</option>`).join("");
  return {
    title: "Tickets",
    html: `<form id="filter-form" class="filters" method="get">
      <label>Search <input name="q" value="${escapeHtml(query)}" /></label>
      <label>Status <select name="status">${options}</select></label>
      <button class="button" type="submit">Apply</button>
    </form>
    <section class="card"><ul class="ticket-list">${tickets.map(ticketRow).join("") || `<li class="empty">No tickets match.</li>`}</ul></section>`
  };
}

function createView() {
  return {
    title: "New ticket",
    html: `<form id="create-form" class="card stack">
      <label>Title <input name="title" required minlength="8" maxlength="140" /></label>
      <label>Description <textarea name="description" required minlength="10" rows="6"></textarea></label>
      <div class="pair"><label>Priority <select name="priority"><option>Low</option><option selected>Medium</option><option>High</option><option>Critical</option></select></label>
      <label>Category <select name="category"><option>Hardware</option><option selected>Software</option><option>Access</option><option>Network</option><option>Email</option></select></label></div>
      <button class="button" type="submit">Open ticket</button>
    </form>`
  };
}

function detailView(user, id) {
  const state = loadState();
  const ticket = state.tickets.find((item) => item.id === id);
  if (!ticket || (user.role === "Employee" && ticket.requesterId !== user.id)) {
    return { title: "Ticket", html: `<section class="card"><p>That ticket is not available to this account.</p></section>` };
  }
  const agent = user.role !== "Employee";
  const comments = ticket.comments.filter((comment) => agent || !comment.internal);
  const assign = agent ? `<form id="assign-form" class="inline-form"><label>Assign to <select name="assigneeId">
      <option value="">Choose an agent</option>
      ${users.filter((person) => person.role !== "Employee").map((person) => `<option value="${person.id}" ${ticket.assigneeId === person.id ? "selected" : ""}>${escapeHtml(person.name)}</option>`).join("")}
    </select></label><button class="button secondary" type="submit">Save assignment</button></form>
    <form id="status-form" class="inline-form"><label>Status <select name="status">
      ${["Open", "InProgress", "Pending", "Resolved", "Closed"].map((status) => `<option value="${status}" ${ticket.status === status ? "selected" : ""}>${statusLabel(status)}</option>`).join("")}
    </select></label><button class="button" type="submit">Update status</button></form>` : "";
  const close = !agent && ticket.status === "Resolved" ? `<form id="close-form"><button class="button" type="submit">Confirm and close</button></form>` : "";
  return {
    title: `SD-${ticket.number}`,
    html: `<article class="card ticket-head"><div><h2>${escapeHtml(ticket.title)}</h2><p class="meta">${escapeHtml(ticket.category)} · ${escapeHtml(userName(ticket.requesterId))} · Assignee ${escapeHtml(ticket.assigneeId ? userName(ticket.assigneeId) : "Unassigned")} · Due ${formatWhen(ticket.due)}</p><p class="prose">${escapeHtml(ticket.description)}</p>${assign}${close}</div>
      <div class="badge-row"><span class="badge ${ticket.priority.toLowerCase()}">${ticket.priority}</span><span class="badge status">${statusLabel(ticket.status)}</span>${isOverdue(ticket) ? `<span class="badge overdue">Overdue</span>` : ""}</div></article>
    <section class="card"><h2>Comments</h2><ol class="timeline">${comments.map((comment) => `<li><header><strong>${escapeHtml(userName(comment.authorId))}</strong>${comment.internal ? `<span class="badge pending">Internal</span>` : ""}</header><p>${escapeHtml(comment.body)}</p></li>`).join("") || `<li class="empty">No comments yet.</li>`}</ol>
      <form id="comment-form" class="stack"><label>Add a comment <textarea name="body" required maxlength="2000"></textarea></label>
      ${agent ? `<label class="check"><input type="checkbox" name="internal" /> Internal note</label>` : ""}<button class="button secondary" type="submit">Add comment</button></form></section>`
  };
}

function healthView() {
  const cards = Object.entries(componentState).map(([name, status]) => `<article class="health-card status-${status.toLowerCase()}"><header><h3>${name}</h3><span class="badge status">${status}</span></header><p class="origin">Simulated</p><p>This reading is generated in the browser so the portfolio remains available without cloud infrastructure.</p></article>`).join("");
  const labs = exercises.map((exercise) => `<article class="exercise"><h3>${escapeHtml(exercise.title)}</h3>
    <p>${exercise.component ? "Changes the simulated component on this page." : "Shows the procedure. This page does not run the command."}</p>
    <pre>${escapeHtml(exercise.command)}</pre>
    <button class="button secondary" type="button" data-exercise="${exercise.id}">Show recovery</button>
    ${activeExercise === exercise.id ? `<p>${escapeHtml(exercise.fix)}</p><button class="button" type="button" data-recover="${exercise.id}">Mark recovered</button>` : ""}
  </article>`).join("");
  return {
    title: "Infrastructure",
    html: `<div class="sim-banner"><strong>Simulated infrastructure.</strong>None of these statuses were collected from AWS, Windows, OpenShift, or SQL Server.</div>
      <section class="health-grid">${cards}</section>
      <section class="card"><h2>Incident exercises</h2><div class="exercise-grid">${labs}</div></section>`
  };
}

document.body.addEventListener("click", (event) => {
  if (event.target.id === "sign-out" || event.target.id === "sign-out-top") {
    sessionStorage.removeItem(SESSION_KEY);
    message = "";
    location.hash = "#/";
    render();
  }
  const exercise = event.target.dataset.exercise;
  if (exercise) {
    const item = exercises.find((entry) => entry.id === exercise);
    activeExercise = exercise;
    if (item.component) {
      componentState[item.component] = item.down;
    }
    render();
  }
  const recover = event.target.dataset.recover;
  if (recover) {
    const item = exercises.find((entry) => entry.id === recover);
    if (item.component) {
      componentState[item.component] = "Healthy";
    }
    activeExercise = null;
    message = `${item.title} marked recovered in the simulation.`;
    render();
  }
});

document.body.addEventListener("submit", (event) => {
  const form = event.target;
  if (form.id === "login-form") {
    event.preventDefault();
    const data = new FormData(form);
    const user = users.find((item) => item.username === String(data.get("username")).trim());
    if (!user || data.get("password") !== PASSWORD) {
      error = "Username or password is incorrect.";
      render();
      return;
    }
    error = "";
    sessionStorage.setItem(SESSION_KEY, user.id);
    location.hash = "#/";
    render();
  }
  if (form.id === "filter-form") {
    event.preventDefault();
    const data = new FormData(form);
    location.hash = `#/tickets?q=${encodeURIComponent(data.get("q") || "")}&status=${encodeURIComponent(data.get("status") || "")}`;
    render();
  }
  if (form.id === "create-form") {
    event.preventDefault();
    const data = new FormData(form);
    const title = String(data.get("title")).trim();
    const description = String(data.get("description")).trim();
    if (title.length < 8 || description.length < 10) {
      message = "";
      error = "Title must be at least 8 characters and description at least 10.";
      render();
      return;
    }
    const state = loadState();
    const user = currentUser();
    const dueHours = { Critical: 4, High: 8, Medium: 24, Low: 72 }[data.get("priority")];
    const now = Date.now();
    const ticket = {
      id: crypto.randomUUID(),
      number: state.nextNumber,
      title,
      description,
      priority: data.get("priority"),
      status: "Open",
      category: data.get("category"),
      requesterId: user.id,
      assigneeId: null,
      created: now,
      updated: now,
      due: now + dueHours * 60 * 60 * 1000,
      resolved: null,
      closed: null,
      comments: [],
      history: [{ action: "Created", actorId: user.id, detail: "Open", at: now }]
    };
    state.nextNumber += 1;
    state.tickets.unshift(ticket);
    saveState(state);
    error = "";
    message = `SD-${ticket.number} was opened in this browser.`;
    location.hash = `#/tickets/${ticket.id}`;
    render();
  }
  if (form.id === "comment-form" || form.id === "assign-form" || form.id === "status-form" || form.id === "close-form") {
    event.preventDefault();
    const id = location.hash.split("/")[2].split("?")[0];
    const state = loadState();
    const ticket = state.tickets.find((item) => item.id === id);
    const user = currentUser();
    const data = new FormData(form);
    if (form.id === "comment-form") {
      ticket.comments.push({ authorId: user.id, body: String(data.get("body")).trim(), internal: data.get("internal") === "on", at: Date.now() });
      message = "Comment stored in this browser.";
    }
    if (form.id === "assign-form" && data.get("assigneeId")) {
      ticket.assigneeId = data.get("assigneeId");
      if (ticket.status === "Open") ticket.status = "InProgress";
      message = "Assignment stored in this browser.";
    }
    if (form.id === "status-form") {
      ticket.status = data.get("status");
      if (ticket.status === "Resolved") ticket.resolved = Date.now();
      if (ticket.status === "Closed") ticket.closed = Date.now();
      message = "Status stored in this browser.";
    }
    if (form.id === "close-form") {
      ticket.status = "Closed";
      ticket.closed = Date.now();
      message = "Ticket closed in this browser.";
    }
    ticket.updated = Date.now();
    saveState(state);
    render();
  }
});

window.addEventListener("hashchange", () => {
  error = "";
  render();
});

render();
