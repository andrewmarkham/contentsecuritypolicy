export type IpRestrictionEntry = {
    id: string;
    value: string;
    site: string;
};

export type BulkIpRestrictionResult = {
    created: IpRestrictionEntry[];
    rejected: string[];
};

export type IpRestrictionClientInfo = {
    ipAddress: string | null;
    protectedEntryIds: string[];
    /** Whether the requested site's allow-list (global entries plus its own) already covers the IP address. */
    isCovered: boolean;
};
