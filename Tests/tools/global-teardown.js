import { aufraeumen } from "./aufraeumen.js";
export default async function globalTeardown() { await aufraeumen({ still: true }); }
