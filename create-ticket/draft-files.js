let ticketDraftDatabase;

function openTicketDraftDatabase() {
    ticketDraftDatabase ??= new Promise((resolve, reject) => {
        const request = indexedDB.open("bugtrack-ticket-drafts", 1);
        request.onupgradeneeded = () => request.result.createObjectStore("files");
        request.onsuccess = () => resolve(request.result);
        request.onerror = () => reject(request.error);
        request.onblocked = () => reject(new Error("Ticket draft database is blocked"));
    }).catch(error => {
        ticketDraftDatabase = undefined;
        throw error;
    });

    return ticketDraftDatabase;
}

async function accessTicketDraftFiles(mode, operation) {
    const database = await openTicketDraftDatabase();
    return new Promise((resolve, reject) => {
        const transaction = database.transaction("files", mode);
        const request = operation(transaction.objectStore("files"));
        transaction.oncomplete = () => resolve(request.result);
        transaction.onabort = () => reject(transaction.error ?? request.error);
    });
}
